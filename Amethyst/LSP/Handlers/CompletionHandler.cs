using Amethyst.AST.Expressions;
using Amethyst.AST.Statements;
using EmmyLua.LanguageServer.Framework.Protocol.Capabilities.Client.ClientCapabilities;
using EmmyLua.LanguageServer.Framework.Protocol.Capabilities.Server;
using EmmyLua.LanguageServer.Framework.Protocol.Message.Client.ShowMessage;
using EmmyLua.LanguageServer.Framework.Protocol.Message.Completion;
using EmmyLua.LanguageServer.Framework.Server.Handler;
using Geode;

namespace Amethyst.LSP.Handlers
{
    public class CompletionHandler(LSPServer server) : CompletionHandlerBase
    {
        protected override async Task<CompletionResponse?> Handle(CompletionParams request, CancellationToken token)
        {
            try
            {
                foreach (var (compiler, handler) in server.Shards.Values)
                {
                    var loc = request.Position.ToGeode(handler.UriToPath(request.TextDocument.Uri));
                    loc = loc with { Column = Math.Clamp(loc.Column - 1, 0, int.MaxValue) };

                    var currentNode = compiler.GetNodeAtLocation(loc);
                    // await Console.Error.WriteLineAsync(currentNode?.GetType().Name);

                    // TODO: Probably make this some sort of generic thing
                    if (currentNode is PropertyExpression prop) return new(prop.GetCompletions());
                    // Pick the block because that's the top level goodie
                    if (compiler.GetNodeAtLocation<BlockNode>(loc) is { } node)
                    {
                        return new([
                            ..node.GetSymbols().Select(i => i.GetCompletion()),
                            ..ExpandUsings(compiler.TypeHandler.GetCompletions().Concat(compiler.GetNormalSymbols().Select(i => i.GetCompletion())), compiler.Roots[loc.File],
                                loc.Line)
                        ]);
                    }

                    if (compiler.Roots.TryGetValue(loc.File, out var root))
                    {
                        return new([
                            ..ExpandUsings(compiler.TypeHandler.GetCompletions().Concat(compiler.GetNormalSymbols().Select(i => i.GetCompletion())), root, loc.Line)
                        ]);
                    }
                }
            }
            catch (Exception e)
            {
                await server.LS.Client.ShowMessage(new()
                {
                    Type = MessageType.Error,
                    Message = $"Unhandled exception during completion: {e.Message}"
                });
            }

            return null;
        }

        protected override Task<CompletionItem> Resolve(CompletionItem item, CancellationToken token) => Task.FromResult(item);

        public override void RegisterCapability(ServerCapabilities serverCapabilities, ClientCapabilities clientCapabilities)
        {
            serverCapabilities.CompletionProvider = new()
            {
                TriggerCharacters = [".", "("],
                ResolveProvider = true
            };
        }

        private static IEnumerable<CompletionItem> ExpandUsings(IEnumerable<CompletionItem> items, IUsingsHolder holder, int line) =>
            items.SelectMany<CompletionItem, CompletionItem>(i => holder.Usings.Where(e => e.StartLine <= line)
                                                                        .Select(e => i.Label.StartsWith(e.Name)
                                                                            ? i with { Label = i.Label[e.Name.Length..], InsertText = i.InsertText?[e.Name.Length..] }
                                                                            : null)
                                                                        .Where(e => e is not null)
                                                                        .Append(i)!);
    }
}