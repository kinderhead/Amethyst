using Amethyst.IR.Instructions;
using Amethyst.IR.Types;
using Geode;
using Geode.Errors;
using Geode.IR;
using Geode.Values;

namespace Amethyst.IR
{
    public static class FunctionContextExtensions
    {
        extension(FunctionContext ctx)
        {
            public ValueRef GetProperty(ValueRef val, string name)
            {
                val = ReferenceType.TryDeref(val, ctx, TryDerefRecursive.ExceptObject);
                if (val.Type.HasProperty(name) is { } t) return ctx.Add(new PropertyInsn(val, LiteralValue.Raw(name), t));
                if (ctx.GetMethodOrNull(val.Type, name) is { } method) return method;
                if (val.Type.DefaultPropertyType is { } t2) return ctx.Add(new PropertyInsn(val, LiteralValue.Raw(name), t2));
                throw new PropertyError(val.Type.ToString(), name);
            }

            public ValueRef? GetMethodOrNull(TypeSpecifier type, string name, TypeSpecifier? effectiveMethodType = null)
            {
                effectiveMethodType ??= type is ReferenceType r1 ? r1.Inner : type;
                var global = ctx.GetGlobal($"{effectiveMethodType.ID}/{name}");
                if (FunctionContext.IsMethod(effectiveMethodType, global) is { } ret) return ret;
                return effectiveMethodType.BaseClass != effectiveMethodType ? ctx.GetMethodOrNull(type, name, effectiveMethodType.BaseClass) : null;
            }

            public IEnumerable<(ValueRef Value, string Name)> GetAllMethods(TypeSpecifier type, TypeSpecifier? effectiveMethodType = null)
            {
                var ret = new List<(ValueRef Value, string Name)>();
                effectiveMethodType ??= type is ReferenceType r1 ? r1.Inner : type;

                foreach (var (id, sym) in ctx.Compiler.IR.Symbols)
                {
                    if (!sym.Hidden && id.Namespace == effectiveMethodType.ID.Namespace && id.Path.StartsWith($"{effectiveMethodType.ID.Path}/") &&
                        id.Path.Split('/').Length == effectiveMethodType.ID.Path.Split('/').Length + 1)
                    {
                        if (FunctionContext.IsMethod(effectiveMethodType, sym.Value) is { } method)
                            ret.Add((method, sym.ID.File));
                    }
                }

                if (effectiveMethodType.BaseClass != effectiveMethodType) ret.AddRange(ctx.GetAllMethods(type, effectiveMethodType.BaseClass));

                return ret;
            }

            public static ValueRef? IsMethod(TypeSpecifier effectiveMethodType, IValue? global)
            {
                switch (global)
                {
                    case IFunctionLike { FuncType.Parameters.Length: >= 1 } func:
                        return FunctionContext.TryMethodConvert(func, effectiveMethodType);
                    case OverloadedFunctionValue overload:
                        foreach (var i in overload.GetAll())
                        {
                            // Don't return the picked function because it would hide the overloads
                            if (FunctionContext.TryMethodConvert(i, effectiveMethodType) is not null) return new(overload);
                        }

                        break;
                }

                return null;
            }

            private static ValueRef? TryMethodConvert(IFunctionLike func, TypeSpecifier effectiveMethodType)
            {
                if (func.FuncType.Parameters.Length == 0) return null;

                // With references
                var genericFunc = func.CloneWithType(func.FuncType.ApplyGenericWithParams([new ReferenceType(effectiveMethodType)]));
                var firstArgType = genericFunc.FuncType.Parameters[0].Type;

                if (firstArgType is ReferenceType r2 && effectiveMethodType.Implements(r2.Inner)) return new(genericFunc);

                // Without references
                genericFunc = func.CloneWithType(func.FuncType.ApplyGenericWithParams([effectiveMethodType]));
                firstArgType = genericFunc.FuncType.Parameters[0].Type;

                if (effectiveMethodType.Implements(firstArgType)) return new(genericFunc);
                return null;
            }
        }
    }
}