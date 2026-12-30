using System.Diagnostics;
using Geode;
using Geode.Errors;
using Geode.IR;

namespace Amethyst.AST.Statements
{
    public partial class BlockNode(LocationRange loc) : Statement(loc)
    {
        public readonly List<Statement> Statements = [];
        private FunctionContext.Scope? lspCache;

        public override void Compile(FunctionContext ctx)
        {
            if (!CompileWithErrorChecking(ctx)) throw new EmptyGeodeError();
        }

        public void Prepend(Statement stmt) => Statements.Insert(0, stmt);
        public void Add(Statement stmt) => Statements.Add(stmt);

        public bool CompileWithErrorChecking(FunctionContext ctx)
        {
            var success = true;

            ctx.PushScope();
            lspCache = ctx.CurrentScope;

            foreach (var i in Statements)
            {
                // ReSharper disable once ConditionIsAlwaysTrueOrFalseAccordingToNullableAPIContract
                if (i is null || !ctx.Compiler.WrapError(i.Location, ctx, [DebuggerNonUserCode]() => i.Compile(ctx))) success = false;
            }

            ctx.PopScope();

            return success;
        }

        public IEnumerable<IGenericSymbol> GetSymbols()
        {
            if (lspCache is null) return [];
            return lspCache.GetAllLocals();
        }
    }
}