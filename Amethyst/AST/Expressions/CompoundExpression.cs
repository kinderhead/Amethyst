using Amethyst.Errors;
using Datapack.Net.Data;
using Geode;
using Geode.Errors;
using Geode.IR;
using Geode.IR.Instructions;
using Geode.Types;

namespace Amethyst.AST.Expressions
{
    public partial class CompoundExpression(LocationRange loc, IEnumerable<KeyValuePair<string, Expression>> values) : Expression(loc)
    {
#pragma warning disable IDE0028 // Wait for C# 15
        public readonly Dictionary<string, Expression> Values = new(values);
#pragma warning restore IDE0028

        protected override ValueRef ExecuteImpl(FunctionContext ctx, TypeSpecifier? expected)
        {
            var type = expected ?? PrimitiveType.Compound;
            if (type.EffectiveType != NBTType.Compound) type = PrimitiveType.Compound;

            if (ctx.GetConstructorOrNull(type) is not null) throw new MissingConstructorError(type.ToString());

            SortedDictionary<string, ValueRef> vals = [];

            foreach (var (k, v) in Values)
            {
                if (QStringType.InvalidQString().IsMatch(k)) throw new QStringError(k);

                if (type.HasProperty(k, true) is not { } t) throw new PropertyError(type.ToString(), k);

                vals[k] = v.Execute(ctx, t);
            }

            foreach (var (k, _) in type.Properties)
            {
                if (!vals.ContainsKey(k) && type.DefaultPropertyValue(k) is { } v) vals[k] = v;
            }

            return ctx.Add(new CompoundInsn(vals, type));
        }
    }
}