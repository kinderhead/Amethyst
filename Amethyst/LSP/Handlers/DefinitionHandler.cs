using EmmyLua.LanguageServer.Framework.Protocol.Capabilities.Client.ClientCapabilities;
using EmmyLua.LanguageServer.Framework.Protocol.Capabilities.Server;
using EmmyLua.LanguageServer.Framework.Protocol.Message.Client.ShowMessage;
using EmmyLua.LanguageServer.Framework.Protocol.Message.Definition;
using EmmyLua.LanguageServer.Framework.Protocol.Model;
using EmmyLua.LanguageServer.Framework.Server.Handler;

namespace Amethyst.LSP.Handlers
{
    public class DefinitionHandler(LSPServer server) : DefinitionHandlerBase
    {
        protected override async Task<DefinitionResponse?> Handle(DefinitionParams request, CancellationToken cancellationToken)
        {
            try
            {
                foreach (var (compiler, handler) in server.Shards.Values)
                {
                    if (compiler.GetNodeAtLocation(request.Position.ToGeode(handler.UriToPath(request.TextDocument.Uri))) is { } node)
                    {
                        // await Console.Error.WriteLineAsync(node.GetType().Name);
                        if (node.OnGoto() is { } res) return new(new Location(handler.PathToUri(res.Start.File), res.ToLSP()));
                        break;
                    }
                }
            }
            catch (Exception e)
            {
                await server.LS.Client.ShowMessage(new()
                {
                    Type = MessageType.Error,
                    Message = $"Unhandled exception during definition goto: {e.Message}"
                });
            }

            return null;
        }

        public override void RegisterCapability(ServerCapabilities serverCapabilities, ClientCapabilities clientCapabilities)
        {
            serverCapabilities.DefinitionProvider = true;
        }
    }
}