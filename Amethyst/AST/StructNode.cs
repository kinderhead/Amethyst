using System.Collections.ObjectModel;
using System.Text;
using Amethyst.AST.Expressions;
using Amethyst.AST.Statements;
using Amethyst.Errors;
using Amethyst.IR;
using Amethyst.IR.Types;
using Datapack.Net.Data;
using Datapack.Net.Utils;
using Geode;
using Geode.Errors;
using Geode.Types;
using Geode.Values;

namespace Amethyst.AST
{
    public enum ContainerType
    {
        Struct,
        Class,
        Entity
    }

    public partial class StructPropertyNode(LocationRange loc, string name, AbstractTypeSpecifier type) : Node(loc)
    {
        public readonly string Name = name;
        public readonly AbstractTypeSpecifier Type = type;
    }

    public partial class StructNode(
        ContainerType type,
        LocationRange loc,
        NamespacedID id,
        AbstractTypeSpecifier? baseClass,
        List<StructPropertyNode> props,
        List<MethodNode> methods,
        bool declared) : RootChild(loc)
    {
        public static readonly ReadOnlySet<string> ReservedProperties = [StructType.TYPE_ID_PROPERTY];
        public readonly AbstractTypeSpecifier? BaseClass = baseClass;
        private readonly Dictionary<string, RawFunctionValue> constructors = [];
        public readonly bool Declared = declared;
        public readonly NamespacedID ID = id;

        private readonly Dictionary<string, RawFunctionValue> methods = [];
        public readonly List<MethodNode> Methods = methods;
        public readonly List<StructPropertyNode> Properties = props;
        private readonly Dictionary<string, TypeSpecifier> props = [];
        public readonly ContainerType Type = type;
        private StructType? selfType;

        public override IGenericSymbol? Symbol => null;
        public override NamespacedID? Provides => ID;

        public override IEnumerable<NamespacedID> GetTypeDependencies(Compiler ctx) => BaseClass is not null ? BaseClass.SoftResolve(ctx, ID.ContainingFolder) : [];

        public override void Process(Compiler ctx, RootNode root)
        {
            if (selfType is not null) throw new InvalidOperationException("Called first pass twice");

            var baseClass = GetBaseClass(ctx);
            if (baseClass is ReferenceType r) baseClass = r.Inner;

            if (Type == ContainerType.Class && !(baseClass is StructType || baseClass == PrimitiveType.Compound)) throw new InvalidBaseClassError(baseClass.ToString());

            selfType = Type switch
            {
                ContainerType.Struct or ContainerType.Class => new StructType(ID, baseClass, props, methods, constructors, this, Type == ContainerType.Class),
                ContainerType.Entity => new EntityType(ID, baseClass, props, methods, constructors, this),
                _ => throw new NotImplementedException()
            };

            if (Type == ContainerType.Class)
            {
                ctx.TypeHandler.Register((GlobalTypeSymbol)new(ID, Location, new ReferenceType(selfType, false)));
                if (!Declared) ctx.TypeHandler.RegisterTypeInfo(selfType);
            }
            else ctx.TypeHandler.Register((GlobalTypeSymbol)new(ID, Location, selfType));
        }

        public override void SecondPass(Compiler ctx, RootNode root)
        {
            if (selfType is null) return; // throw new InvalidOperationException("Called second pass before first pass");

            foreach (var i in Properties)
            {
                props[i.Name] = i.Type.Resolve(ctx, ID.ContainingFolder);
                RecursePropertyType(ctx, props[i.Name], selfType);

                if (Type != ContainerType.Class && props[i.Name] is ReferenceType && props[i.Name] is not WeakReferenceType) throw new ReferencePropertyError(i.Name);
                if (ReservedProperties.Contains(i.Name)) throw new ReservedNameError(i.Name);
            }

            ConstructorNode? constructor = null;

            foreach (var i in Methods)
            {
                i.Process(ctx, root);

                if (i is ConstructorNode c)
                {
                    constructors[i.ID.File] = (RawFunctionValue?)ctx.IR.GetGlobal(i.ID) ?? throw new UndefinedSymbolError(i.ID.ToString());
                    constructor = c;
                }
                else if (i is not NullFunction)
                {
                    var type = i.GetFunctionType(ctx);
                    methods[i.ID.File] = (RawFunctionValue?)ctx.IR.GetGlobal(i.ID) ?? throw new UndefinedSymbolError(i.ID.ToString());

                    var thisIsVirtual = i.Modifiers.HasFlag(FunctionModifiers.Virtual);

                    if (thisIsVirtual && Type != ContainerType.Class) throw new VirtualMethodError();
                    if (selfType.HierarchyMethod(i.ID.File)?.Function.Type is FunctionType other)
                    {
                        var otherIsVirtual = other.Modifiers.HasFlag(FunctionModifiers.Virtual);

                        switch (otherIsVirtual)
                        {
                            case true when !thisIsVirtual:
                                throw new MissingVirtualError(i.ID.File);
                            case false:
                                throw new CannotOverrideError(i.ID.File);
                        }

                        if (other.ReturnType != type.ReturnType || other.Parameters.Length != type.Parameters.Length ||
                            other.Parameters.Skip(1).Zip(type.Parameters.Skip(1)).Any(i => i.First != i.Second))
                            throw new InvalidOverrideSignatureError(i.ID.File);
                    }
                }
            }

            if (constructor is null && Type == ContainerType.Class)
            {
                constructor = new(Location, [], FunctionModifiers.Inline, ID.ToString(), [], GetBaseClass(ctx) is ReferenceType cls
                    ? new CallExpression(Location, new VariableExpression(Location, cls.Inner.ID.ToString()), [])
                    : null, Declared ? null : new(Location));
                constructor.Process(ctx, root);
            }

            if (ctx.IR.GetConstructorOrNull(selfType.BaseClass) is not null && constructor?.BaseCall is null) throw new MissingConstructorError(selfType.BaseClass.ToString());
            if (Properties.Count != 0 && Type == ContainerType.Struct && selfType.EffectiveType != NBTType.Compound) throw new PropertyError(selfType.ToString());
            if (Type == ContainerType.Class && !Declared) GenerateMetaMethods(ctx, root, methods);
        }

        public override void GenDeclaration(StringBuilder builder, Compiler ctx)
        {
            builder.Append($"{Type switch
            {
                ContainerType.Struct => "struct",
                ContainerType.Class => "declare class",
                ContainerType.Entity => "entitydef",
                _ => throw new NotImplementedException()
            }} {ID}");

            var baseClass = GetBaseClass(ctx);
            if (baseClass.ID != ID && baseClass != PrimitiveType.Compound && baseClass != EntityType.Dummy) builder.Append($" implements {baseClass}");

            builder.Append(" {");
            builder.AppendLine();

            foreach (var i in Properties)
            {
                builder.AppendLine($"    {i.Type.Resolve(ctx, ID.ContainingFolder)} {i.Name};");
            }

            foreach (var i in Methods)
            {
                i.GenDeclaration(builder, ctx);
            }

            builder.Append('}');
            builder.AppendLine();
        }

        public TypeSpecifier GetBaseClass(Compiler ctx) =>
            BaseClass?.Resolve(ctx, ID.ContainingFolder) ?? (Type == ContainerType.Entity ? EntityType.Dummy : PrimitiveType.Compound);

        private void RecursePropertyType(Compiler ctx, TypeSpecifier type, TypeSpecifier parent)
        {
            if (type is ReferenceType) return;
            if (type == selfType!)
            {
                // Remove type so that the compilation can continue
                ctx.TypeHandler.Remove(ID);
                ctx.TypeHandler.Remove(parent.ID); // SecondPass is ordered so this is needed
                throw new CircularDependencyError(ID.ToString());
            }

            foreach (var i in type.Properties.Values)
            {
                RecursePropertyType(ctx, i, type);
            }
        }

        private void GenerateMetaMethods(Compiler ctx, RootNode root, Dictionary<string, RawFunctionValue> methods) => GenerateGCMark(ctx, root, methods);

        private void GenerateGCMark(Compiler ctx, RootNode root, Dictionary<string, RawFunctionValue> methods)
        {
            var id = new NamespacedID($"{ID}/{GeodeBuilder.INTERNAL_PATH}/mark".ToLower());
            var body = new BlockNode(Location);

            body.Add(new GCMarkStatement(Location));

            var func = new FunctionNode(Location, [], FunctionModifiers.Virtual, new SimpleAbstractTypeSpecifier(Location, "builtin:void"),
                id, [new(ParameterModifiers.Macro, new SimpleAbstractTypeSpecifier(Location, ID.ToString()), "this", Location)], body)
            {
                Visible = false
            };

            methods["@mark"] = func.ProcessAndGetFunc(ctx, root);
        }
    }
}