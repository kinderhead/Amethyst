using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using Amethyst.Daemon;
using Datapack.Net.Pack;
using Spectre.Console.Cli;

namespace Amethyst.Cli
{
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.AllFields | DynamicallyAccessedMemberTypes.AllProperties)]
    public class CompileOptions : CommandSettings, IAmethystOptions
    {
        [CommandOption("--run")]
        [Description("Run the datapack if built successfully.")]
        public bool Run { get; set; }

        [CommandOption("-o|--output")]
        [Description("Zipped datapack, defaults to first input file's name.")]
        public required string Output { get; set; }

        [CommandOption("--data")]
        [Description("Path to a folder to include in final data pack.")]
        public string? Data { get; set; }

        [CommandOption("--description")]
        [Description("Data pack description.")]
        public string? Description { get; set; }

        [CommandOption("-p|--pack-format")]
        [Description("Data pack version to support. Defaults to latest")]
        public PackFormat PackFormat { get; set; }

        [CommandOption("-d|--debug")]
        [Description("Enable debug checks.")]
        public bool Debug { get; set; }

        [CommandOption("--dump-ir")]
        [Description("Dump Geode IR and don't compile to datapack.")]
        public bool DumpIR { get; set; }

        [CommandOption("-O")]
        [Description("Set the opimization level.")]
        [DefaultValue(1)]
        public int OptimizationLevel { get; set; }

        [CommandOption("-c|--dump-cmd")]
        [Description("Dump non-std functions to console.")]
        public bool DumpCommands { get; set; }

        [CommandOption("--disable-compute")]
        [Description("Disable generating and using number providers and /compute.")]
        public bool DisableCompute { get; set; }

        [CommandOption("-I|--include")]
        [Description("Paths to data packs to include references to.")]
        public string[] Include { get; set; } = [];

        [CommandOption("-L|--link")]
        [Description("Paths to data packs to link into the output.")]
        public string[] Link { get; set; } = [];

        [CommandArgument(0, "<inputs>")]
        [Description("Files to compile.")]
        public required string[] Inputs { get; set; }
    }

    public class CompileCommand : Command<CompileOptions>
    {
        public override int Execute(CommandContext context, CompileOptions settings, CancellationToken cancellationToken)
        {
            // ReSharper disable once NullCoalescingConditionIsAlwaysNotNullAccordingToAPIContract
            settings.Output ??= Path.GetFileName(settings.Inputs[0]) + ".zip";
            if (settings.PackFormat.Major == 0) settings.PackFormat = PackFormat.Latest;

            var compiler = new Compiler(settings);

            if (!compiler.CompileWithProgress()) return 1;
            if (settings.Run) Runner.RunDatapack(new() { Datapacks = [settings.Output, .. settings.Include] }, compiler.FileHandler);

            return 0;
        }
    }
}