using System.Text;
using Amethyst.AST.Statements;
using Amethyst.Errors;
using Amethyst.IR;
using Amethyst.LSP;
using Datapack.Net.Utils;
using EmmyLua.LanguageServer.Framework.Protocol.Message.Hover;
using Geode;
using Geode.IR;
using Geode.Types;
using Geode.Values;

namespace Amethyst.AST
{
    public partial class FunctionNode(
        LocationRange loc,
        List<NamespacedID> tags,
        FunctionModifiers modifiers,
        AbstractTypeSpecifier ret,
        NamespacedID id,
        List<AbstractParameter> parameters,
        BlockNode? body) : RootChild(loc)
    {
        public readonly BlockNode? Body = body;
        public readonly FunctionModifiers Modifiers = modifiers;
        public readonly NamespacedID OriginalID = id;
        public readonly List<AbstractParameter> Parameters = parameters;
        public readonly AbstractTypeSpecifier ReturnType = ret;
        public readonly List<NamespacedID> Tags = tags;

        private FunctionType? funcType;

        private IGenericSymbol? symbol;
        public NamespacedID ID { get; protected set; } = id;

        public bool ShouldCompile => Body is not null;

        public override NamespacedID? Provides => null;
        public override IGenericSymbol? Symbol => symbol;

        public override IEnumerable<NamespacedID> GetTypeDependencies(Compiler ctx) =>
            ReturnType.SoftResolve(ctx, ID.ContainingFolder).Concat(Parameters.SelectMany(i => i.Type.SoftResolve(ctx, ID.ContainingFolder)));

        public override void Process(Compiler ctx, RootNode root) => ProcessAndGetFunc(ctx, root);

        public override void SecondPass(Compiler ctx, RootNode root)
        {
        }

        public override void GenDeclaration(StringBuilder builder, Compiler ctx)
        {
            builder.AppendLine($"{GetFunctionType(ctx).ToString(OriginalID.ToString(), true)};");
        }

        public RawFunctionValue ProcessAndGetFunc(Compiler ctx, RootNode root)
        {
            var type = GetFunctionType(ctx, true);
            var realID = Mangle(type.ParameterTypes);

            // Keep the function's internal ID unchanged if it has no parameters.
            var func = Modifiers.HasFlag(FunctionModifiers.Virtual)
                ? new VirtualMethodValue(type.Parameters.Length == 0 ? ID : realID, type, Location)
                : new RawFunctionValue(type.Parameters.Length == 0 ? ID : realID, type, Location);

            if (ctx.IR.GetGlobal(ID) is OverloadedFunctionValue overload) overload.Add(func);
            else
            {
                symbol = new GlobalSymbol(ID, Location, new OverloadedFunctionValue(ID).Add(func), false);
                ctx.IR.AddSymbol((GlobalSymbol)symbol);
            }

            ctx.IR.AddSymbol(new(realID, Location, func, true));
            ID = realID;

            root.Functions.Add(this);

            return func;
        }

        public FunctionType GetFunctionType(Compiler ctx, bool recompute = false)
        {
            if (recompute || funcType is null)
            {
                funcType = new(Modifiers, ReturnType.Resolve(ctx, ID.ContainingFolder),
                    Parameters.Select(i =>
                        new Parameter(i.Modifiers, i.Type.Resolve(ctx, ID.ContainingFolder), i.Name)));
            }

            return funcType;
        }

        public bool Compile(Compiler compiler, out FunctionContext? ctx)
        {
            if (Body is null) throw new InvalidOperationException("Cannot compile declared function");
            ctx = null;

            var type = GetFunctionType(compiler);

            ctx = new(compiler, (RawFunctionValue)compiler.IR.Symbols[ID].Value, Tags, Location);

            if (Body.Statements.Count == 0 || Body.Statements.Last() is not ReturnStatement)
            {
                if (type.ReturnType is VoidType)
                {
                    Body.Add(new ReturnStatement(Location, null)
                    {
                        Visible = false
                    });
                }
                else
                {
                    compiler.Errors.Add(new MissingReturnError().Bind(Location));
                    return false;
                }
            }

            if (!Body.CompileWithErrorChecking(ctx)) return false;

            ctx.Finish();

            return true;
        }

        protected virtual NamespacedID Mangle(TypeArray args) => args.Mangle(ID);
    }

    public partial class AbstractParameter(ParameterModifiers modifiers, AbstractTypeSpecifier type, string name, LocationRange loc) : Node(loc)
    {
        public readonly ParameterModifiers Modifiers = modifiers;
        public readonly string Name = name;
        public readonly AbstractTypeSpecifier Type = type;

        public override HoverResponse? OnHover()
        {
            if (Type.LSPCache is null) return null;

            var sb = new StringBuilder();
            if (Modifiers == ParameterModifiers.Macro) sb.Append("macro ");
            sb.Append($"{Type.LSPCache} {Name}");

            return LSPUtils.GenericHover(sb.ToString());
        }
    }
}