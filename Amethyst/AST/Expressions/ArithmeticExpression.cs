using Datapack.Net.Function.Commands;
using Geode;
using Geode.Equations;
using Geode.IR;
using Geode.IR.Instructions;
using Geode.Types;

namespace Amethyst.AST.Expressions
{
    public partial class ArithmeticExpression(LocationRange loc, Expression left, ScoreOperation op, Expression right) : Expression(loc)
    {
        public readonly Expression Left = left;
        public readonly ScoreOperation Op = op;
        public readonly Expression Right = right;

        protected override ValueRef ExecuteImpl(FunctionContext ctx, TypeSpecifier? expected)
        {
            if (ctx.Compiler.IR.CanUseCompute) return ctx.Add(new ComputeInsn(Compute(ctx)));

            var left = ctx.AddLoad(Left.Execute(ctx, PrimitiveType.Int));
            var right = ctx.AddLoad(Right.Execute(ctx, PrimitiveType.Int));

            return Op switch
            {
                ScoreOperation.Add => ctx.Add(new AddInsn(left, right)),
                ScoreOperation.Sub => ctx.Add(new SubInsn(left, right)),
                ScoreOperation.Mul => ctx.Add(new MulInsn(left, right)),
                ScoreOperation.Div => ctx.Add(new DivInsn(left, right)),
                ScoreOperation.Mod => ctx.Add(new ModInsn(left, right)),
                _ => throw new NotImplementedException()
            };
        }

        protected override Equation ComputeImpl(FunctionContext ctx) => new ScoreboardOperationEquation(Left.Compute(ctx), Op, Right.Compute(ctx));
    }
}