using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using Spectre.Console;
using Spectre.Console.Cli;

namespace Amethyst.Cli
{
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.AllFields | DynamicallyAccessedMemberTypes.AllProperties)]
    public class DefaultCommandOptions : CommandSettings
    {
        [CommandOption("-v|--version")]
        [Description("Print the version and close.")]
        public bool Version { get; set; }
    }

    public class DefaultCommand : Command<DefaultCommandOptions>
    {
        public override int Execute(CommandContext context, DefaultCommandOptions settings, CancellationToken cancellationToken)
        {
            if (settings.Version)
            {
                AnsiConsole.WriteLine($"Amethyst version {Utils.GetFormattedVersion()}");
                return 0;
            }

            AnsiConsole.WriteLine("No arguments specified. Run amethyst --help for more information");
            return 0;
        }
    }
}