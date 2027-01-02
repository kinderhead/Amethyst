import { connect } from "net";
import { ExtensionContext, ExtensionMode } from "vscode";

import {
    LanguageClient,
    LanguageClientOptions,
    ServerOptions,
    TransportKind
} from "vscode-languageclient/node";

let client: LanguageClient;

export function activate(context: ExtensionContext) {
    const serverOptions: ServerOptions = context.extensionMode === ExtensionMode.Development ? async () => {
        let socket = connect({
            host: "localhost",
            port: 5007
        });

        return {
            writer: socket,
            reader: socket
        };
    } : {
        command: "amethyst",
        args: ["lsp"],
        transport: TransportKind.stdio
    };

    const clientOptions: LanguageClientOptions = {
        documentSelector: [{ scheme: 'file', language: 'amethyst' }],
    };

    client = new LanguageClient(
        'amethystLSP',
        'Amethyst LSP',
        serverOptions,
        clientOptions
    );

    client.start();
}

export function deactivate(): Thenable<void> | undefined {
    if (!client) {
        return undefined;
    }
    return client.stop();
}
