using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Amethyst.Antlr;
using Amethyst.AST;
using Amethyst.AST.Intrinsics;
using Amethyst.GC;
using Amethyst.IR;
using Amethyst.IR.Types;
using Antlr4.Runtime;
using Datapack.Net.Function;
using Datapack.Net.Reader;
using Geode;
using Geode.Errors;
using Geode.IR;
using Geode.IR.Instructions;
using Geode.Types;
using Geode.Values;
using GlobExpressions;
using Spectre.Console;
using Random = Amethyst.AST.Intrinsics.Random;

namespace Amethyst
{
    public record struct CompilerFile(string Contents, bool Export);

    public class Compiler : ICompiler
    {
        public const string SHARD_PROJECT = "shard.json";

        public readonly FunctionContext GlobalInitFunc;
        public readonly IAmethystOptions Options;
        public readonly Dictionary<string, RootNode> Roots = [];

        public readonly TypeHandler TypeHandler;

        private string? coreLibPath;

        public AmethystFileHandler FileHandler;

        public Compiler(IAmethystOptions opts)
        {
            Options = opts;
            TypeHandler = new(this);

            GetCoreLib();
            FileHandler = new(CoreLibPath);

            IR = new(Options, this, FileHandler, "amethyst");

            GlobalInitFunc = GetGlobalInitFunc();
            RegisterGlobals();
        }

        public string CoreLibPath => coreLibPath ?? throw new("No core library has been loaded");

        public GeodeBuilder IR { get; }
        public List<GeodeError> Errors { get; } = [];

        [DebuggerNonUserCode] // Hide this on the call stack
        public bool WrapError(LocationRange loc, Action cb)
        {
            try
            {
                cb();
            }
            catch (GeodeError e)
            {
                Errors.Add(e.Bind(loc));
                return false;
            }

            return true;
        }

        [DebuggerNonUserCode] // Hide this on the call stack
        public bool WrapError<T>(LocationRange loc, Func<T> cb, out T ret)
        {
            T realRet = default!;
            var success = WrapError(loc, () => realRet = cb());
            ret = realRet;

            return success;
        }

        [DebuggerNonUserCode] // Hide this on the call stack
        public bool WrapError(LocationRange loc, FunctionContext ctx, Action cb)
        {
            ctx.LocationStack.Push(loc);

            try
            {
                cb();
            }
            catch (GeodeError e)
            {
                Errors.Add(e.Bind(loc));
                return false;
            }
            finally
            {
                ctx.LocationStack.Pop();
            }

            return true;
        }

        public bool CompileWithProgress()
        {
            var start = Stopwatch.GetTimestamp();
            var success = AnsiConsole.Progress().Columns(
                new SpinnerColumn(),
                new TaskDescriptionColumn(),
                new ProgressBarColumn
                {
                    CompletedStyle = new(Color.Violet)
                },
                new PercentageColumn()).Start(ctx =>
            {
                var task = ctx.AddTask("[darkviolet]Loading files...[/]", false);
                try
                {
                    return Compile(task);
                }
                finally
                {
                    ctx.RemoveTask(task);
                }
            });

            AnsiConsole.Write("\e[1A\e[1A\e[1A");

            foreach (var i in Errors)
            {
                i.Display(FileHandler);
            }

            if (success)
            {
                AnsiConsole.MarkupLineInterpolated($"[darkviolet]Compiled in [/][gold1]{Math.Round(Stopwatch.GetElapsedTime(start).TotalSeconds, 2)}s[/]");

                if (Options.DumpCommands)
                {
                    foreach (var i in IR.Functions)
                    {
                        if (i.Decl.ID.Namespace != "amethyst"
#if DEBUG
                            || i.Tags.Any(i => i.ToString().Contains("debug"))
#endif
                           ) i.FancyPrintCommands();
                    }
                }
            }

            return success;
        }

        public bool Compile(ProgressTask? task = null, bool lspMode = false)
        {
            if (!SupportedVersions.Versions.ContainsValue(Options.PackFormat)) AnsiConsole.MarkupLineInterpolated($"[red]Pack format {Options.PackFormat} is not supported[/]");

            try
            {
                LoadFiles();
            }
            catch (FileNotFoundException e)
            {
                if (!lspMode)
                {
                    // Probably should report this somehow
                    AnsiConsole.MarkupLineInterpolated(e.FileName is not null
                        ? $"[red]Could not load file {e.FileName}[/]"
                        : (FormattableString)$"[red]FileNotFoundException: {e.Message}[/]");
                }

                return false;
            }

            task?.MaxValue = FileHandler.Files.Count;
            task?.Description = "[darkviolet]Parsing...[/]";
            task?.StartTask();

            // TODO: Remove this in favor of checking the size of Errors
            var errored = false;

            foreach (var (k, v) in FileHandler.Files)
            {
                task?.Description = $"[darkviolet]Parsing {k}...[/]";
                if (!ParseFile(k, v)) errored = true;
                task?.Increment(1);
            }

            // if (errored) return false;

            task?.Value = 0;
            task?.MaxValue = Roots.Count;
            task?.Description = "[darkviolet]Processing...[/]";

            foreach (var i in Roots)
            {
                task?.Description = $"[darkviolet]Processing {i.Key.EscapeMarkup()}...[/]";
                if (!i.Value.BuildSoftTypes()) errored = true;
                task?.Increment(1);
            }

            // if (errored) return false;

            task?.Description = "[darkviolet]Building symbols...[/]";
            if (!TypeHandler.GenerateSymbols()) errored = true;

            TypeHandler.GenerateTypeInfo(GlobalInitFunc);
            GenerateGCMarkFunction();

            task?.Value = 0;
            task?.MaxValue = Roots.Count;
            task?.Description = "[darkviolet]Compiling...[/]";
            task?.StartTask();

            foreach (var i in Roots)
            {
                task?.Description = $"[darkviolet]Compiling {i.Key.EscapeMarkup()}...[/]";
                if (!i.Value.CompileFunctions(out var funcs)) errored = true;
                else IR.AddFunctions(funcs);
                task?.Increment(1);
            }

            if (GlobalInitFunc.Start.Instructions.Count != 0)
            {
                GlobalInitFunc.Add(new ReturnInsn());
                GlobalInitFunc.Finish();
                IR.AddFunctions(GlobalInitFunc);
            }

            if (IR.GetGlobal("amethyst:init") is not null) IR.Datapack.Tags.GetTag("minecraft:load", "function").Values.Add("amethyst:init");

            if (!lspMode) GenerateSymbolTable();

            task?.Description = "[darkviolet]Generating commands...[/]";

            // The LSP handles compiling
            if (!lspMode)
            {
                if (errored || !IR.Compile())
                    return false;
            }

            return !errored;
        }

        public void LoadFiles()
        {
            List<string> inputs = [];

            foreach (var glob in Options.Inputs.Select(i => i.Replace('\\', '/')))
            {
                var lastSlash = 0;
                var firstStar = -1;

                for (var i = 0; i < glob.Length; i++)
                {
                    if (glob[i] == '/') lastSlash = i;

                    if (glob[i] == '*')
                    {
                        firstStar = i;
                        break;
                    }
                }

                if (firstStar == -1)
                {
                    inputs.Add(glob);
                    continue;
                }

                string[] globToCheck = lastSlash == 0
                    ? [.. Glob.Files(Directory.GetCurrentDirectory(), glob)]
                    : [.. Glob.Files(glob[..lastSlash], glob[(lastSlash + 1)..])];

                if (globToCheck.Length == 0) AnsiConsole.MarkupInterpolated($"[bold yellow]Warning:[/] No files found for glob \"{glob}\"\n");
                else inputs.AddRange(globToCheck.Select(i => Path.Join(glob[..lastSlash], i)));
            }

            foreach (var i in inputs)
            {
                FileHandler.LoadFile(i, true);
            }

            foreach (var i in GetCoreLib())
            {
                FileHandler.LoadFile(i, false);
            }

            foreach (var i in Options.Include)
            {
                if (new DatapackReader(i).ReadFileOrNull(".d.ame") is { } def) FileHandler.LoadFile($"{i}.d.ame", def, false);
            }

            foreach (var i in Options.Link)
            {
                if (new DatapackReader(i).ReadFileOrNull(".d.ame") is { } def) FileHandler.LoadFile($"{i}.d.ame", def, true);
                IR.Datapack.Merge(i);
            }
        }

        public bool ParseFile(string filename, CompilerFile file)
        {
            var input = new AntlrInputStream(file.Contents);
            var lexer = new AmethystLexer(input);
            var tokens = new CommonTokenStream(lexer);
            var parser = new AmethystParser(tokens);
            var visitor = new Visitor(filename, this);

            var error = new ParserErrorHandler(filename, file.Contents, visitor);
            lexer.RemoveErrorListeners();
            lexer.AddErrorListener(error);
            parser.RemoveErrorListeners();
            parser.AddErrorListener(error);

            var root = parser.root();
            // if (error.Errored) return false;
            Roots[filename] = (RootNode)visitor.Visit(root);

            foreach (var i in Roots[filename].RootChildren)
            {
                i.Export = file.Export;
            }

            return !error.Errored;
        }

        private void GenerateGCMarkFunction()
        {
            var ctx = new FunctionContext(this,
                new(new("amethyst", GeodeBuilder.INTERNAL_PATH + "/" + GeodeBuilder.UniqueString), FunctionType.VoidFunc, LocationRange.None), ["amethyst:gc/mark"],
                LocationRange.None, true);

            foreach (var (_, val) in IR.Symbols)
            {
                GCHelper.Mark(val.Value, ctx);
            }

            if (ctx.Start.Instructions.Count == 0) return;

            ctx.Add(new ReturnInsn());
            ctx.Finish();
            IR.AddFunctions(ctx);
        }

        private void GenerateSymbolTable()
        {
            var syms = new StringBuilder();

            foreach (var i in Roots.SelectMany(i => i.Value.RootChildren))
            {
                if (i.Export) WrapError(i.Location, () => i.GenDeclaration(syms, this));
            }

            IR.Datapack.AddMiscFile(".d.ame", syms.ToString());
        }

        private void RegisterGlobals()
        {
            TypeHandler.Register(PrimitiveType.Bool);
            TypeHandler.Register(PrimitiveType.Byte);
            TypeHandler.Register(PrimitiveType.Short);
            TypeHandler.Register(PrimitiveType.Int);
            TypeHandler.Register(PrimitiveType.Long);
            TypeHandler.Register(PrimitiveType.Float);
            TypeHandler.Register(PrimitiveType.Double);
            TypeHandler.Register(PrimitiveType.String);
            TypeHandler.Register(PrimitiveType.List);
            TypeHandler.Register(PrimitiveType.Compound);
            TypeHandler.Register(EntityType.Dummy);

            TypeHandler.Register(new VoidType());
            TypeHandler.Register(new UnsafeStringType());
            TypeHandler.Register(new QStringType());
            TypeHandler.Register(new IntRangeType());
            TypeHandler.Register(new FloatRangeType());
            TypeHandler.Register(new TargetSelectorType());

            Register(new Print());
            Register(new CountOf());
            Register(new ListAdd());
            Register(new ListPop());
            Register(new ListSize());
            Register(new ListWhere());
            Register(new ListAll());
            Register(new ListRemoveAt());
            Register(new StringLength());
            Register(new Summon());
            Register(new Kill());
            Register(new Random());
            Register(new Contains());
            Register(new Abs());
            Register(new Sqrt());
            Register(new Sin());
            Register(new Cos());
            Register(new Round());
            Register(new Floor());
            Register(new Ceil());
            Register(new Truncate());
            Register(new Pow());

            IR.AddSymbol(new("builtin:null", LocationRange.None, new NullValue(), false));
            IR.AddSymbol(new("amethyst:stack", LocationRange.None, new StorageValue(IR.RuntimeID, "stack", new ListType(PrimitiveType.Compound)), false));
            IR.AddSymbol(new("amethyst:type_info", LocationRange.None, new StorageValue(IR.RuntimeID, "type_info", new SimpleMapType(PrimitiveType.Compound)), false));

            IR.Register(new Score("amethyst_id", "dummy"));
        }

        protected FunctionContext GetGlobalInitFunc() => new(this,
            new(new("amethyst", GeodeBuilder.INTERNAL_PATH + "/" + GeodeBuilder.UniqueString), FunctionType.VoidFunc,
                LocationRange.None), ["amethyst:var"], LocationRange.None, true);

        public void Register(Intrinsic func) => IR.Symbols[func.ID] = new(func.ID, LocationRange.None, func, false);

        public IEnumerable<string> GetCoreLib()
        {
            if (AttemptCoreLibLoad(Path.Join(AppContext.BaseDirectory, "std"), out var normal)) return normal;
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux) && AttemptCoreLibLoad("/usr/lib/amethyst/std", out var linux)) return linux;

            throw new FileNotFoundException("The standard library could not be loaded. Try reinstalling Amethyst");
        }

        private bool AttemptCoreLibLoad(string path, out IEnumerable<string> files)
        {
            files = GetAllAmethystFilesFromDirectory(path);

            if (files.Any())
            {
                coreLibPath = path;
                return true;
            }

            return false;
        }

        public Node? GetNodeAtLocation(Location loc, IEnumerable<Type>? exclusion = null) => GetNodeAtLocation<Node>(loc, exclusion);

        public T? GetNodeAtLocation<T>(Location loc, IEnumerable<Type>? exclusion = null) where T : Node
        {
            if (Roots.TryGetValue(loc.File, out var root)) return root.GetNodeAtLocation<T>(loc, exclusion);
            return null;
        }

        public IEnumerable<IGenericSymbol> GetNormalSymbols() => Roots.Values.SelectMany(i => i.RootChildren).Select(i => i.Symbol).Where(i => i is not null)!;

        public static IEnumerable<string> GetAllAmethystFilesFromDirectory(string dir) => Glob.Files(dir, "**/*.ame").Select(i => Path.Join(dir, i));
    }
}