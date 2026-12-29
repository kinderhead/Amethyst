using EmmyLua.LanguageServer.Framework.Protocol.Capabilities.Client.ClientCapabilities;
using EmmyLua.LanguageServer.Framework.Protocol.Capabilities.Server;
using EmmyLua.LanguageServer.Framework.Protocol.Message.Client.ShowMessage;
using EmmyLua.LanguageServer.Framework.Protocol.Message.Hover;
using EmmyLua.LanguageServer.Framework.Server.Handler;

namespace Amethyst.LSP.Handlers
{
    public class HoverHandler(LSPServer server) : HoverHandlerBase
    {
        protected override async Task<HoverResponse?> Handle(HoverParams request, CancellationToken token)
        {
            try
            {
                foreach (var (compiler, handler) in server.Shards.Values)
                {
                    if (compiler.GetNodeAtLocation(request.Position.ToGeode(handler.UriToPath(request.TextDocument.Uri))) is { } node)
                    {
                        // await Console.Error.WriteLineAsync(node.GetType().Name);
                        if (node.OnHover() is { } res) return res;
                        break;
                    }
                }
            }
            catch (Exception e)
            {
                await server.LS.Client.ShowMessage(new()
                {
                    Type = MessageType.Error,
                    Message = $"Unhandled exception during hover: {e.Message}"
                });
            }

            return null;
        }

        public override void RegisterCapability(ServerCapabilities serverCapabilities, ClientCapabilities clientCapabilities)
        {
            serverCapabilities.HoverProvider = true;
        }
    }
}