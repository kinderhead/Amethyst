using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using Amethyst.LSP;
using Spectre.Console.Cli;

namespace Amethyst.Cli
{
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.AllFields | DynamicallyAccessedMemberTypes.AllProperties)]
    public class LSPCommandOptions : CommandSettings
    {
        [CommandOption("-p|--port")]
        [Description("Specify a TCP port to host the server on. Defaults to stdio if omitted.")]
        public int? Port { get; set; }
    }

    public class LSPCommand : AsyncCommand<LSPCommandOptions>
    {
        public override async Task<int> ExecuteAsync(CommandContext context, LSPCommandOptions settings, CancellationToken cancellationToken)
        {
            await new LSPServer().Run(settings.Port, cancellationToken);
            return 0;
        }
    }
}