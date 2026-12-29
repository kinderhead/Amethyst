using EmmyLua.LanguageServer.Framework.Protocol.Capabilities.Client.ClientCapabilities;
using EmmyLua.LanguageServer.Framework.Protocol.Capabilities.Server;
using EmmyLua.LanguageServer.Framework.Protocol.Message.Client.ShowMessage;
using EmmyLua.LanguageServer.Framework.Protocol.Message.Completion;
using EmmyLua.LanguageServer.Framework.Server.Handler;

namespace Amethyst.LSP.Handlers
{
    public class CompletionHandler(LSPServer server) : CompletionHandlerBase
    {
        protected override async Task<CompletionResponse?> Handle(CompletionParams request, CancellationToken token)
        {
            try
            {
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
                TriggerCharacters = [".", ":", "("],
                ResolveProvider = true
            };
        }
    }
}