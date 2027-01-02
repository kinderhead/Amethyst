using System.Globalization;
using System.Text.RegularExpressions;
using Amethyst.Antlr;
using Amethyst.AST.Expressions;
using Amethyst.AST.Statements;
using Antlr4.Runtime;
using Antlr4.Runtime.Misc;
using Antlr4.Runtime.Tree;
using Datapack.Net.Data;
using Datapack.Net.Function;
using Datapack.Net.Function.Commands;
using Datapack.Net.Pack;
using Datapack.Net.Utils;
using Geode;
using Geode.Chains;
using Geode.Errors;
using Geode.Types;
using Geode.Util;

namespace Amethyst.AST
{
    public partial class Visitor(string filename, Compiler compiler) : AmethystBaseVisitor<Node>
    {
        public readonly Compiler Compiler = compiler;
        public readonly string Filename = filename;

        private string currentNamespace = "minecraft";
        private NamespacedID currentStructID = "builtin:void";

        public override Node Visit(IParseTree tree)
        {
            try
            {
                return base.Visit(tree);
            }
            catch
            {
                return new VoidStatement();
            }
        }

        public override Node VisitRoot([NotNull] AmethystParser.RootContext context)
        {
            var root = new RootNode(Loc(context), Compiler);

            foreach (var i in context.children)
            {
                if (i.GetText() is "<EOF>" or ";") continue;

                switch (i)
                {
                    case AmethystParser.NsContext ns:
                        currentNamespace = Visit(ns.id());
                        break;
                    case AmethystParser.FunctionContext func:
                        root.RootChildren.Add((FunctionNode)Visit(func));
                        break;
                    case AmethystParser.InitAssignmentStatementContext init:
                        root.RootChildren.Add(new GlobalVariableNode(Loc(init), Visit(init.type()), IdentifierToID(Visit(init.id())),
                            init.expression() is null ? null : Visit(init.expression())));
                        break;
                    case AmethystParser.StructDeclContext type:
                        root.RootChildren.Add((RootChild)Visit(type));
                        break;
                    case AmethystParser.UsingStatementContext usings:
                    {
                        var id = Visit(usings.id());
                        root.Usings.Add((id.Contains(':') ? id + '/' : id + ':', Loc(usings).Start.Line));
                        break;
                    }
                }
            }

            return root;
        }

        public override Node VisitFunction([NotNull] AmethystParser.FunctionContext context)
        {
            if (!ShouldCompile(context.conditionalComp())) return new NullFunction();

            var mod = FunctionModifiers.None;
            foreach (var i in context.functionModifier())
            {
                if (i.GetText() == "virtual") mod |= FunctionModifiers.Virtual;
                else if (i.GetText() == "inline") mod |= FunctionModifiers.Inline;
            }

            var tags = new List<NamespacedID>();

            foreach (var i in context.functionTag())
            {
                var text = Visit(i.id());
                if (text == "minecraft:load") tags.Add("amethyst:load");
                else if (text.Contains(':')) tags.Add(text);
                else
                {
                    switch (text)
                    {
                        case "tick":
                            tags.Add(new("minecraft", text));
                            break;
                        case "load":
                            tags.Add(new("amethyst", text));
                            break;
                        default:
                            tags.Add(new(currentNamespace, text));
                            break;
                    }
                }
            }

            return new FunctionNode(Loc(context), tags, mod, Visit(context.type()), IdentifierToID(Visit(context.name)), Visit(context.paramList()), Visit(context.block()));
        }

        public override Node VisitStatement([NotNull] AmethystParser.StatementContext context)
        {
            if (!ShouldCompile(context.conditionalComp())) return new VoidStatement();
            return Visit(context.children[context.conditionalComp().Length]);
        }

        public override Node VisitBlock([NotNull] AmethystParser.BlockContext context)
        {
            var block = new BlockNode(Loc(context));

            foreach (var i in context.statement())
            {
                block.Add(Visit(i));
            }

            return block;
        }

        public override Node VisitStructDecl([NotNull] AmethystParser.StructDeclContext context)
        {
            if (!ShouldCompile(context.conditionalComp())) return new NullFunction();

            var props = context.declaration()
                               .Where(i => ShouldCompile(i.conditionalComp()))
                               .Select(i => new StructPropertyNode(Loc(i), i.RawIdentifier().GetText(), Visit(i.type()))).ToList();

            var id = IdentifierToID(Visit(context.id()));
            var oldSID = currentStructID;
            currentStructID = id;

            var oldNs = currentNamespace;
            currentNamespace = id.ToString();
            List<MethodNode> methods = [.. context.method().Select(i => (MethodNode)Visit(i))];
            currentNamespace = oldNs;

            ContainerType type;

            if (context.Struct() is not null) type = ContainerType.Struct;
            else if (context.EntityDef() is not null) type = ContainerType.Entity;
            else type = ContainerType.Class;

            var ret = new StructNode(type, Loc(context), id, context.simpleType() is null ? null : Visit(context.simpleType()), props, methods, context.Declare() is not null);
            currentStructID = oldSID;
            return ret;
        }

        public override Node VisitMethod([NotNull] AmethystParser.MethodContext context)
        {
            if (!ShouldCompile(context.conditionalComp())) return new NullFunction();

            var mod = FunctionModifiers.None;
            foreach (var i in context.functionModifier().Length == 0 ? context.methodModifier().Select(i => i.GetText()) : context.functionModifier().Select(i => i.GetText()))
            {
                switch (i)
                {
                    case "virtual":
                        mod |= FunctionModifiers.Virtual;
                        break;
                    case "inline":
                        mod |= FunctionModifiers.Inline;
                        break;
                }
            }

            var id = IdentifierToID(context.RawIdentifier().GetText());
            var args = Visit(context.paramList());
            var block = Visit(context.block());

            if (context.type() is not null) return new MethodNode(Loc(context), [], mod, Visit(context.type()), id, currentStructID, args, block);
            return new ConstructorNode(Loc(context), [], mod, currentStructID, args, context.expression() is null ? null : Visit(context.expression()), block);
        }

        public override Node VisitInitAssignmentStatement([NotNull] AmethystParser.InitAssignmentStatementContext context)
        {
            var flags = StorageModifiers.None;
            if (context.Const().Length > 0) flags |= StorageModifiers.Const;
            if (context.Static().Length > 0) flags |= StorageModifiers.Static;

            return new InitAssignmentNode(
                Loc(context),
                flags,
                Visit(context.type()),
                new(Loc(context.id()), Visit(context.id())),
                context.expression() is null ? null : Visit(context.expression()));
        }

        public override Node VisitExpressionStatement([NotNull] AmethystParser.ExpressionStatementContext context) =>
            new ExpressionStatement(Loc(context), Visit(context.expression()));

        public override Node VisitExecuteStatement([NotNull] AmethystParser.ExecuteStatementContext context) =>
            new ExecuteStatement(Loc(context),
                context.executeSubcommand().Select(i => (ExecuteStatementSubcommand)Visit(i)),
                Visit(context.statement().First()),
                context.statement().Length == 2 ? Visit(context.statement().Last()) : null);

        public override Node VisitExecuteSubcommand([NotNull] AmethystParser.ExecuteSubcommandContext context)
        {
            if (context.If() is not null) return new IfSubcommand(Loc(context), Visit(context.expression()));
            if (context.As() is not null) return new AsSubcommand(Loc(context), Visit(context.expression()));
            if (context.At() is not null) return new AtSubcommand(Loc(context), Visit(context.expression()));

            throw new NotImplementedException();
        }

        public override Node VisitForStatement([NotNull] AmethystParser.ForStatementContext context) =>
            new ForStatement(Loc(context),
                context.initAssignmentStatement() is not null
                    ? (Statement?)Visit(context.initAssignmentStatement())
                    : null, Visit(context.cond), Visit(context.it), Visit(context.statement()));

        public override Node VisitReturnStatement([NotNull] AmethystParser.ReturnStatementContext context) =>
            new ReturnStatement(Loc(context), context.expression() is null ? null : Visit(context.expression()));

        public override Node VisitLoopControlStatement([NotNull] AmethystParser.LoopControlStatementContext context) =>
            new LoopControlStatement(Loc(context), context.Continue() is not null ? LoopControlType.Continue : LoopControlType.Break);

        public override Node VisitCommandStatement([NotNull] AmethystParser.CommandStatementContext context)
        {
            var cmd = context.Command().GetText().Trim()[2..];
            var loc = Loc(context);

            // Ignore new line
            loc = loc with { End = loc.End with { Column = loc.End.Column - 1 } };

            var frags = new List<Expression>();

            foreach (Match i in CommandExprRegex().Matches(cmd))
            {
                if (i.Groups["other"].Success)
                {
                    var val = i.Groups["other"].Value;
                    frags.Add(new LiteralExpression(new(
                            loc.Start with { Column = loc.Start.Column + i.Groups["other"].Index },
                            loc.End with { Column = loc.Start.Column + i.Groups["other"].Index + i.Groups["other"].Length }),
                        new NBTRawString(val)));
                    continue;
                }

                var match = i.Groups["content"];

                var input = CharStreams.fromString(match.Value);
                var lexer = new AmethystLexer(input);
                var tokens = new CommonTokenStream(lexer);
                var parser = new AmethystParser(tokens);
                var visitor = new SubVisitor(this, loc.Start with { Column = loc.Start.Column + 2 + match.Index });

                var error = new ParserErrorHandler(Filename, Compiler.FileHandler.GetFile(Filename), visitor);
                lexer.RemoveErrorListeners();
                lexer.AddErrorListener(error);
                parser.RemoveErrorListeners();
                parser.AddErrorListener(error);

                var expr = parser.expression();
                frags.Add(visitor.Visit(expr));

                if (error.Errored) throw new(); // Do this later
            }

            return new CommandStatement(loc, frags);
        }

        public override Node VisitType([NotNull] AmethystParser.TypeContext context)
        {
            if (context.simpleType() is { } simple) return Visit(simple);
            if (context.LSquareBrak() is not null) return new AbstractListTypeSpecifier(Loc(context), Visit(context.type()));
            if (context.LBrak() is not null) return new AbstractMapTypeSpecifier(Loc(context), Visit(context.type()));
            if (context.And() is not null) return new AbstractReferenceTypeSpecifier(Loc(context), Visit(context.type()));
            if (context.WeakRef() is not null) return new AbstractWeakReferenceTypeSpecifier(Loc(context), Visit(context.type()));
            if (context.abstractParamList() is not null) return new AbstractFunctionTypeSpecifier(Loc(context), Visit(context.type()), Visit(context.abstractParamList()));

            throw new NotImplementedException();
        }

        public override Node VisitSimpleType([NotNull] AmethystParser.SimpleTypeContext context)
        {
            if (context.id() is { } id) return new SimpleAbstractTypeSpecifier(Loc(context), Visit(id));

            throw new NotImplementedException();
        }

        public override Node VisitExpression([NotNull] AmethystParser.ExpressionContext context) => Visit(context.children.First());

        public override Node VisitAssignmentExpression([NotNull] AmethystParser.AssignmentExpressionContext context)
        {
            if (context.expression() is null) return Visit(context.newExpression());

            var type = AssignmentType.Normal;

            if (context.PlusEq() is not null) type = AssignmentType.Addition;
            else if (context.MinusEq() is not null) type = AssignmentType.Subtraction;
            else if (context.StarEq() is not null) type = AssignmentType.Multiplication;
            else if (context.SlashEq() is not null) type = AssignmentType.Division;
            else if (context.PercentEq() is not null) type = AssignmentType.Modulus;

            return new AssignmentExpression(Loc(context), (Expression)Visit(context.newExpression()), type, Visit(context.expression()));
        }

        public override Node VisitNewExpression([NotNull] AmethystParser.NewExpressionContext context)
        {
            if (context.logicalExpression() is not null) return Visit(context.logicalExpression());

            return new NewExpression(Loc(context), Visit(context.type()), Visit(context.expressionList()));
        }

        public override Node VisitLogicalExpression([NotNull] AmethystParser.LogicalExpressionContext context)
        {
            var node = (Expression)Visit(context.children.First());
            for (var i = 1; i < context.children.Count; i++)
            {
                var op = context.children[i].GetText() == "&&" ? LogicalOperation.And : LogicalOperation.Or;
                node = new LogicalExpression(Loc(context), node, op, (Expression)Visit(context.children[++i]));
            }

            return node;
        }

        public override Node VisitEqualityExpression([NotNull] AmethystParser.EqualityExpressionContext context)
        {
            var node = (Expression)Visit(context.children.First());
            for (var i = 1; i < context.children.Count; i++)
            {
                var op = context.children[i].GetText() == "==" ? ComparisonOperator.Eq : ComparisonOperator.Neq;
                node = new ComparisonExpression(Loc(context), node, op, (Expression)Visit(context.children[++i]));
            }

            return node;
        }

        public override Node VisitRelationalExpression([NotNull] AmethystParser.RelationalExpressionContext context)
        {
            var node = (Expression)Visit(context.children.First());
            for (var i = 1; i < context.children.Count; i++)
            {
                var op = context.children[i].GetText() switch
                {
                    ">" => ComparisonOperator.Gt,
                    "<" => ComparisonOperator.Lt,
                    ">=" => ComparisonOperator.Gte,
                    _ => ComparisonOperator.Lte
                };
                node = new ComparisonExpression(Loc(context), node, op, (Expression)Visit(context.children[++i]));
            }

            return node;
        }

        public override Node VisitAdditiveExpression([NotNull] AmethystParser.AdditiveExpressionContext context)
        {
            var node = (Expression)Visit(context.children.First());
            for (var i = 1; i < context.children.Count; i++)
            {
                var op = context.children[i].GetText() == "+" ? ScoreOperation.Add : ScoreOperation.Sub;
                node = new ArithmeticExpression(Loc(context), node, op, (Expression)Visit(context.children[++i]));
            }

            return node;
        }

        public override Node VisitMultiplicativeExpression([NotNull] AmethystParser.MultiplicativeExpressionContext context)
        {
            var node = (Expression)Visit(context.children.First());
            for (var i = 1; i < context.children.Count; i++)
            {
                var op = context.children[i].GetText() switch
                {
                    "*" => ScoreOperation.Mul,
                    "/" => ScoreOperation.Div,
                    "%" => ScoreOperation.Mod,
                    _ => throw new NotImplementedException()
                };
                node = new ArithmeticExpression(Loc(context), node, op, (Expression)Visit(context.children[++i]));
            }

            return node;
        }

        public override Node VisitCastExpression([NotNull] AmethystParser.CastExpressionContext context)
        {
            if (context.type() is not null) return new CastExpression(Loc(context), Visit(context.type()), (Expression)Visit(context.castExpression()));
            return Visit(context.unaryExpression());
        }

        public override Node VisitUnaryExpression([NotNull] AmethystParser.UnaryExpressionContext context)
        {
            var node = (Expression)Visit(context.children.Last());
            for (var i = context.children.Count - 2; i >= 0; i--)
            {
                node = context.children[i].GetText() switch
                {
                    "++" => new UnaryExpression(Loc(context), UnaryOperation.Increment, node),
                    "--" => new UnaryExpression(Loc(context), UnaryOperation.Decrement, node),
                    "!" => new NotExpression(Loc(context), node),
                    "-" => new UnaryExpression(Loc(context), UnaryOperation.Negate, node),
                    "&" => new UnaryExpression(Loc(context), UnaryOperation.Reference, node),
                    "^" => new UnaryExpression(Loc(context), UnaryOperation.WeakReference, node),
                    "*" => new UnaryExpression(Loc(context), UnaryOperation.Dereference, node),
                    _ => node
                };
            }

            return node;
        }

        public override Node VisitPostfixExpression([NotNull] AmethystParser.PostfixExpressionContext context)
        {
            var node = (Expression)Visit(context.children.First());

            for (var i = 1; i < context.children.Count; i++)
            {
                node = context.children[i] switch
                {
                    AmethystParser.ExpressionListContext call => new CallExpression(Loc(call), node, Visit(call)),
                    AmethystParser.IndexExpressionContext ind => new IndexExpression(Loc(ind), node, Visit(ind.expression())),
                    AmethystParser.PropertyExpressionContext prop =>
                        new PropertyExpression(Loc(prop), node, new(prop.RawIdentifier() is { } id ? Loc(id) : LocationRange.None, prop.RawIdentifier()?.GetText() ?? "")),
                    _ => throw new NotImplementedException()
                };
            }

            return node;
        }

        public override Node VisitRangeExpression([NotNull] AmethystParser.RangeExpressionContext context)
        {
            if (context.children.Count == 1) return Visit(context.children[0]);
            if (context.children[0].GetText() == "..") return new RangeExpression(Loc(context), null, (Expression)Visit(context.primaryExpression()[0]));

            return new RangeExpression(Loc(context), (Expression)Visit(context.primaryExpression()[0]),
                context.primaryExpression().Length == 1 ? null : (Expression)Visit(context.primaryExpression()[1]));
        }


        public override Node VisitPrimaryExpression([NotNull] AmethystParser.PrimaryExpressionContext context)
        {
            if (context.Boolean() is { } b) return new LiteralExpression(Loc(context), new NBTBool(b.GetText() == "true"));
            if (context.id() is { } id) return new VariableExpression(Loc(context), Visit(id));
            if (context.String() is { } str) return new LiteralExpression(Loc(context), new NBTString(NBTString.Unescape(str.GetText()[1..^1])));
            if (context.Number() is { } i) return new LiteralExpression(Loc(context), ParseNumber(i.GetText()));
            if (context.expression() is { } expr) return Visit(expr);

            return Visit(context.children[0]);
        }

        public override Node VisitListLiteral([NotNull] AmethystParser.ListLiteralContext context) => new ListExpression(Loc(context), [.. context.expression().Select(Visit)]);

        public override Node VisitCompoundLiteral([NotNull] AmethystParser.CompoundLiteralContext context) =>
            new CompoundExpression(Loc(context),
                context.compoundKeyPair().Select(i =>
                    i.RawIdentifier() is not null
                        ? new(i.RawIdentifier().GetText(), Visit(i.expression()))
                        : new KeyValuePair<string, Expression>(NBTString.Unescape(i.String().GetText()[1..^1]), Visit(i.expression()))));

        public override Node VisitTargetSelector([NotNull] AmethystParser.TargetSelectorContext context)
        {
            var type = context.TargetSelectorVariable().GetText().Last() switch
            {
                'p' => TargetType.p,
                'e' => TargetType.e,
                'a' => TargetType.a,
                'n' => TargetType.n,
                's' => TargetType.s,
                _ => TargetType.r
            };

            var args = new MultiDictionary<string, Expression>();

            foreach (var i in context.targetSelectorArgument())
            {
                var arg = i.RawIdentifier().GetText();
                Expression expr;

                if (i.expression() is null)
                {
                    if (arg is not "tag" and not "team") throw new TargetSelectorEmptyArgumentError(arg);

                    expr = new LiteralExpression(Loc(i), "");

                    if (i.Not() is not null) expr = new NotExpression(Loc(i), expr);
                }
                else expr = Visit(i.expression());

                args.Add(arg, expr);
            }

            return new TargetSelectorExpression(Loc(context), type, args);
        }

        public AbstractTypeSpecifier Visit(AmethystParser.TypeContext context) => (AbstractTypeSpecifier)Visit((IParseTree)context);
        public AbstractTypeSpecifier Visit(AmethystParser.SimpleTypeContext context) => (AbstractTypeSpecifier)Visit((IParseTree)context);

        public BlockNode? Visit(AmethystParser.BlockContext? context) => context is null ? null : (BlockNode)Visit((IParseTree)context);
        public Statement Visit(AmethystParser.StatementContext context) => (Statement)Visit((IParseTree)context);
        public Expression Visit(AmethystParser.ExpressionContext context) => (Expression)Visit((IParseTree)context);

        public List<Expression> Visit(AmethystParser.ExpressionListContext context) => [.. context.expression().Select(Visit)];

        public static ParameterModifiers Visit(params AmethystParser.ParamModifierContext[] context) =>
            context.Where(e => e.GetText() == "macro").Aggregate(ParameterModifiers.None, (current, _) => current | ParameterModifiers.Macro);

        public List<AbstractParameter> Visit(AmethystParser.ParamListContext context) =>
        [
            .. context.paramPair().Select(i => new AbstractParameter(Visit(i.paramModifier()), Visit(i.type()), Visit(i.id()), Loc(i)))
        ];

        public List<(ParameterModifiers, AbstractTypeSpecifier)> Visit(AmethystParser.AbstractParamListContext context) =>
        [
            .. context.abstractParamPair().Select(i => (Visit(i.paramModifier()), Visit(i.type())))
        ];

        public static string Visit(AmethystParser.IdContext context) => context.GetText();

        public LocationRange Loc(ParserRuleContext ctx) => LocOffset(LocationUtils.From(Filename, ctx));
        public LocationRange Loc(ITerminalNode node) => LocOffset(LocationUtils.From(Filename, node));

        public virtual Location LocOffset(Location loc) => loc;
        public LocationRange LocOffset(LocationRange loc) => new(LocOffset(loc.Start), LocOffset(loc.End));

        public NamespacedID IdentifierToID(string name)
        {
            if (name.Contains(':')) return new(name);
            return new(currentNamespace, name);
        }

        public bool ShouldCompile(params IEnumerable<AmethystParser.ConditionalCompContext> conditions)
        {
            foreach (var i in conditions)
            {
                var version = new PackFormat(ParseNumber(i.Number().GetText()).CastFloat().Value.ToString(CultureInfo.InvariantCulture));

                if (i.Gt() is not null && !(Compiler.Options.PackFormat > version)) return false;
                if (i.Gte() is not null && !(Compiler.Options.PackFormat >= version)) return false;
                if (i.Lt() is not null && !(Compiler.Options.PackFormat < version)) return false;
                if (i.Lte() is not null && !(Compiler.Options.PackFormat <= version)) return false;
            }

            return true;
        }

        public static NBTValue ParseNumber(string raw)
        {
            switch (char.ToLower(raw.Last()))
            {
                case 'b':
                    return new NBTByte(sbyte.Parse(raw[..^1]));
                case 's':
                    return new NBTShort(short.Parse(raw[..^1]));
                case 'i':
                    return new NBTInt(int.Parse(raw[..^1]));
                default:
                    if (raw.Contains('.')) return new NBTDouble(double.Parse(raw));
                    return new NBTInt(int.Parse(raw));
                case 'l':
                    return new NBTLong(long.Parse(raw[..^1]));
                case 'f':
                    return new NBTFloat(float.Parse(raw[..^1]));
                case 'd':
                    return new NBTDouble(double.Parse(raw[..^1]));
            }
        }

        [GeneratedRegex(@"(?<other>[^\$]+)|\$\((?<content>(?>[^()]+|(?<open>\()|(?<-open>\)))+(?(open)(?!)))\)")]
        private static partial Regex CommandExprRegex();
    }
}