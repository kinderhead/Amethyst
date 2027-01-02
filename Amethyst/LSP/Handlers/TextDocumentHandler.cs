using EmmyLua.LanguageServer.Framework.Protocol.Capabilities.Client.ClientCapabilities;
using EmmyLua.LanguageServer.Framework.Protocol.Capabilities.Server;
using EmmyLua.LanguageServer.Framework.Protocol.Capabilities.Server.Options;
using EmmyLua.LanguageServer.Framework.Protocol.Message.TextDocument;
using EmmyLua.LanguageServer.Framework.Protocol.Model.TextEdit;
using EmmyLua.LanguageServer.Framework.Server.Handler;

namespace Amethyst.LSP.Handlers
{
    public class TextDocumentHandler(LSPServer server) : TextDocumentHandlerBase
    {
        protected override Task Handle(DidOpenTextDocumentParams request, CancellationToken token)
        {
            foreach (var (_, handler) in server.Shards.Values)
            {
                handler.Open(request.TextDocument.Uri);
            }

            return Task.CompletedTask;
        }

        protected override async Task Handle(DidChangeTextDocumentParams request, CancellationToken token)
        {
            foreach (var (_, handler) in server.Shards.Values)
            {
                handler.Update(request.TextDocument.Uri, request.ContentChanges[0].Text);
            }

            await server.InitializeShards();
        }

        protected override Task Handle(DidCloseTextDocumentParams request, CancellationToken token)
        {
            foreach (var (_, handler) in server.Shards.Values)
            {
                handler.Close(request.TextDocument.Uri);
            }

            return Task.CompletedTask;
        }

        protected override Task Handle(WillSaveTextDocumentParams request, CancellationToken token) => Task.CompletedTask;
        protected override Task<List<TextEdit>?> HandleRequest(WillSaveTextDocumentParams request, CancellationToken token) => Task.FromResult<List<TextEdit>?>(null);

        public override void RegisterCapability(ServerCapabilities serverCapabilities, ClientCapabilities clientCapabilities)
        {
            serverCapabilities.TextDocumentSync = new TextDocumentSyncOptions
            {
                Change = TextDocumentSyncKind.Full,
                OpenClose = true,
                WillSave = false,
                WillSaveWaitUntil = false,
                Save = false
            };
        }
    }
}