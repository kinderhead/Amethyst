using System.Diagnostics;
using System.Text;
using Datapack.Net.Utils;
using Geode;
using Geode.Errors;
using Geode.IR;

namespace Amethyst.AST
{
    public partial class RootNode(LocationRange loc, Compiler ctx) : Node(loc), IUsingsHolder
    {
        public readonly Compiler Ctx = ctx;
        public readonly List<FunctionNode> Functions = [];
        public readonly List<IRootChild> RootChildren = [];

        public List<(string Name, int StartLine)> Usings { get; } = [("minecraft:", 0), ("builtin:", 0)];

        public bool BuildSoftTypes()
        {
            var success = true;
            Ctx.IR.UsingsHolder.Value = this;

            foreach (var i in RootChildren)
            {
                if (!Ctx.WrapError(i.Location, () => Ctx.TypeHandler.RegisterSoftType(i))) success = false;
            }

            return success;
        }

        public bool BuildSymbols()
        {
            var success = true;
            Ctx.IR.UsingsHolder.Value = this;

            foreach (var i in RootChildren)
            {
                if (!Ctx.WrapError(i.Location, [DebuggerNonUserCode]() => { i.Process(Ctx, this); })) success = false;
            }

            return success;
        }

        public bool CompileFunctions(out List<FunctionContext> funcs)
        {
            var success = true;
            Ctx.IR.UsingsHolder.Value = this;
            funcs = [];

            foreach (var i in Functions)
            {
                try
                {
                    if (!i.ShouldCompile) continue;
                    if (!i.Compile(Ctx, out var ctx) || ctx is null) success = false;
                    else funcs.Add(ctx);
                }
                catch (GeodeError e)
                {
                    Ctx.Errors.Add(e.Bind(i.Location));
                    success = false;
                }
            }

            return success;
        }
    }

    public interface IRootChild
    {
        LocationRange Location { get; }
        NamespacedID? Provides { get; }
        bool Export { get; set; }

        IGenericSymbol? Symbol { get; }

        IEnumerable<NamespacedID> GetTypeDependencies(Compiler ctx);
        void Process(Compiler ctx, RootNode root);
        void SecondPass(Compiler ctx, RootNode root);
        void GenDeclaration(StringBuilder builder, Compiler ctx);
    }
}