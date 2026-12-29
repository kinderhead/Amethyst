using Datapack.Net;
using Datapack.Net.Function;
using Datapack.Net.Function.Commands;
using Datapack.Net.Pack;
using Datapack.Net.Utils;
using Geode.Errors;
using Geode.IR;
using Geode.IR.Passes;
using Geode.Types;
using Geode.Values;
using Spectre.Console;

namespace Geode
{
    public class GeodeBuilder
    {
        public const string INTERNAL_PATH = "zz_internal";
        public static readonly string[] RuntimeStorageUsed = ["stack", "tmp"];

        public readonly ICompiler Compiler;

        private readonly SortedDictionary<int, ScoreValue> constants = [];
        public readonly DP Datapack;
        public readonly IFileHandler FileHandler;

        public readonly List<FunctionContext> Functions = [];
        private readonly List<MCFunction> functionsToRemove = [];
        public readonly Macroizer Macroizer;

        public readonly string Namespace;
        public readonly IOptions Options;
        private readonly SortedSet<Score> registeredScores = [];
        public readonly IEntityTarget RuntimeEntity;
        public readonly NamespacedID RuntimeID;

        public readonly Dictionary<NamespacedID, GlobalSymbol> Symbols = [];
        public readonly List<Command> UserInitCommands = [];

        public readonly ThreadLocal<IUsingsHolder> UsingsHolder = new(() => null!);

        private bool failed;

        public GeodeBuilder(IOptions opts, ICompiler compiler, IFileHandler handler, string baseNamespace)
        {
            Namespace = baseNamespace;
            RuntimeID = new(baseNamespace, "runtime");
            RuntimeEntity = new NamedTarget(baseNamespace);

            Options = opts;
            Datapack = GetDP(Options);
            Compiler = compiler;
            FileHandler = handler;
            Macroizer = new(this);
        }

        public bool CanUseCompute => !Options.DisableCompute && Options.PackFormat >= new PackFormat(121, 0);
        public NamespacedID RandomID => new(Namespace, UniqueString);
        public static string UniqueString => Guid.NewGuid().ToString();

        public void AddFunctions(params IEnumerable<FunctionContext> funcs) => Functions.AddRange(funcs);

        public bool Compile(bool skipEmit = false)
        {
            failed = false;

            ApplyPasses();
            if (failed) return false;

            AllocateRegisters();

            if (Options.DumpIR) DumpIR();
            if (failed) return false;
            if (!RenderFunctions()) return false;

            if (!skipEmit)
            {
                CleanFunctions();
                SetupDefaultFunctions();
                AddDataFiles();

                Datapack.Optimize();
                Datapack.Build();
            }

            return true;
        }

        private void ApplyPasses()
        {
            // ApplyPass<InlinePass>();
            ApplyPass<Mem2RegPass>();
            ApplyPass<ResolvePass>();
            ApplyPass<PhiPass>();
        }

        private bool RenderFunctions()
        {
            foreach (var i in Functions)
            {
                try
                {
                    i.Render(this);
                }
                catch (EmptyGeodeError)
                {
                    return false;
                }
            }

            return true;
        }

        private void CleanFunctions()
        {
            foreach (var i in functionsToRemove)
            {
                Datapack.Functions.Remove(i);
            }
        }

        private void SetupDefaultFunctions()
        {
            var init = GetInitFunc();
            Register(init);
            Datapack.Tags.GetTag(new(Namespace, "init"), "function").Values.Add(init.ID);

            var cleanup = GetCleanupFunc();
            Register(cleanup);
            Datapack.Tags.GetTag(new(Namespace, "cleanup"), "function").Values.Add(cleanup.ID);
        }

        private void AddDataFiles()
        {
            if (Options.Data is not null && Path.Exists(Options.Data))
            {
                foreach (var i in Directory.EnumerateFiles(Options.Data, "*", SearchOption.AllDirectories))
                {
                    Datapack.AddExtraFile(i, Path.Join("data", Path.GetRelativePath(Options.Data, i)));
                }
            }
        }

        public T ApplyPass<T>() where T : IPass, new() => ApplyPass(new T());

        public T ApplyPass<T>(T pass) where T : IPass
        {
            if (pass.MinimumOptimizationLevel > Options.OptimizationLevel) return pass;

            foreach (var i in Functions)
            {
                try
                {
                    pass.Apply(i);
                }
                catch (EmptyGeodeError)
                {
                    failed = true;
                }
            }

            return pass;
        }

        public void AllocateRegisters()
        {
            var inout = ApplyPass<InOutPass>();
            var graph = ApplyPass(new LifetimePass(inout));

            foreach (var func in Functions)
            {
                func.AllocateRegisters(this, graph.Graphs[func]);
            }
        }

        public void DumpIR()
        {
            foreach (var i in Functions)
            {
                if (!i.Decl.ID.ToString().StartsWith("amethyst:core")) AnsiConsole.WriteLine(i.Dump() + '\n');
            }
        }

        public ScoreValue Score(string name, TypeSpecifier? type = null)
        {
            var score = new Score(name, "dummy");
            Register(score);
            return new(RuntimeEntity, score, type);
        }

        public ScoreValue Reg(int num, TypeSpecifier? type = null) => Score($"reg_{num}", type);
        public ScoreValue Temp(int num, TypeSpecifier? type = null) => Score($"tmp_{num}", type);

        public ScoreValue Constant(int num)
        {
            if (!constants.TryGetValue(num, out var score)) constants[num] = score = Score($"_{num}");

            return score;
        }

        public StorageValue TempStorage(TypeSpecifier type) => new(RuntimeID, $"tmp.{UniqueString}", type);

        public void AddSymbol(GlobalSymbol sym)
        {
            if (Symbols.TryGetValue(sym.ID, out var old)) throw new RedefinedSymbolError(sym.ID.ToString(), old.Location);

            Symbols[sym.ID] = sym;
        }

        public StorageValue AddGlobal(NamespacedID id, TypeSpecifier type, LocationRange loc, string context = "globals")
        {
            var val = new StorageValue(new NamespacedID(id.Namespace, context), id.Path.Replace('/', '.'), type);
            AddSymbol(new(id, loc, val, false));
            return val;
        }

        public (FunctionContext ctx, RawFunctionValue func) AnonymousFunction(FunctionType type)
        {
            var func = new RawFunctionValue(new("amethyst", INTERNAL_PATH + "/" + UniqueString), type, LocationRange.None);
            var ctx = new FunctionContext(Compiler, func, [], LocationRange.None);
            AddFunctions(ctx);
            return (ctx, func);
        }

        public IValue? GetGlobal(NamespacedID id) => GetGlobalSymbol(id)?.Value;
        public GlobalSymbol? GetGlobalSymbol(NamespacedID id) => Symbols.GetValueOrDefault(id);
        public GlobalSymbol? GetGlobalSymbolWalk(string baseNamespace, string name) => NamespaceWalk(baseNamespace, name, Symbols);
        public IValue? GetGlobalWalk(string baseNamespace, string name) => NamespaceWalk(baseNamespace, name, Symbols)?.Value;

        public IValue? GetConstructorOrNull(TypeSpecifier type)
        {
            if (GetGlobal(type.ID) is { Type: FunctionType funcType } v && funcType.ReturnType == type) return v;
            return null;
        }

        public void Register(MCFunction func) => Datapack.Functions.Add(func);
        public void Register(Score score) => registeredScores.Add(score);

        public void Unregister(MCFunction func) => functionsToRemove.Add(func);

        private MCFunction GetInitFunc()
        {
            var func = new MCFunction(new(Namespace, $"{INTERNAL_PATH}/{UniqueString}"));

            func.Add(new DataCommand.Modify(new Storage(RuntimeID), "stack").Set().Value("[{}]"));
            func.Add(new DataCommand.Remove(new Storage(RuntimeID), "null"));
            func.Add(new DataCommand.Remove(new Storage(RuntimeID), "tmp"));

            foreach (var i in registeredScores)
            {
                func.Add(new Scoreboard.Objectives.Add(i));
            }

            foreach (var i in constants)
            {
                func.Add(new Scoreboard.Players.Set(i.Value.Target, i.Value.Score, i.Key));
            }

            func.Add([.. UserInitCommands]);

            return func;
        }

        private MCFunction GetCleanupFunc()
        {
            var func = new MCFunction(new(Namespace, $"{INTERNAL_PATH}/{UniqueString}"));

            foreach (var i in RuntimeStorageUsed)
            {
                func.Add(new DataCommand.Remove(RuntimeID, i));
            }

            foreach (var i in registeredScores)
            {
                func.Add(new Scoreboard.Objectives.Remove(i));
            }

            return func;
        }

        public static T? NamespaceWalk<T>(string baseNamespace, string name, Dictionary<NamespacedID, T> syms)
        {
            if (syms.TryGetValue(new(baseNamespace, name), out var v)) return v;

            if (baseNamespace.Contains('/')) return NamespaceWalk(baseNamespace[..baseNamespace.LastIndexOf('/')], name, syms);
            if (baseNamespace.Contains(':')) return NamespaceWalk(baseNamespace[..baseNamespace.LastIndexOf(':')], name, syms);

            return default;
        }

        private static DP GetDP(IOptions opts) => new(opts.Output,
            new MCMeta().SetDescription(opts.Description ?? "A project made with Amethyst.").SetMinVersion(opts.PackFormat).SetMaxVersion(opts.PackFormat));

        public void RequireCompute()
        {
            if (!Compiler.IR.CanUseCompute)
            {
                var options = Compiler.IR.Options;
                throw new ComputeNotSupportedError(options.PackFormat, options.DisableCompute);
            }
        }
    }
}