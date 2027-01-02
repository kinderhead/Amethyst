using System.Runtime.ExceptionServices;
using Amethyst.Cli;
using Amethyst.Cli.Clusters;
using Amethyst.Cli.Daemon;
using Amethyst.Cli.Data;
using Amethyst.Cli.Shards;
using Spectre.Console;
using Spectre.Console.Cli;
using Tmds.Utils;

namespace Amethyst
{
    internal class Program
    {
        private static int Main(string[] args)
        {
            if (ExecFunction.IsExecFunctionCommand(args)) return ExecFunction.Program.Main(args);
            if (args is not ["lsp", ..])
                AnsiConsole.MarkupLine("[yellow]Amethyst is currently in development. Report issues at [aqua underline]https://github.com/kinderhead/Amethyst/issues[/].[/]\n");

#pragma warning disable IL3050
            var app = new CommandApp();
#pragma warning restore IL3050

            app.SetDefaultCommand<DefaultCommand>();
            app.Configure(config =>
            {
                config.SetApplicationName("amethyst");
                config.Settings.MaximumIndirectExamples = 100;

                // config.Settings.HelpProviderStyles = new()
                // {
                //     Arguments = new()
                //     {
                //         RequiredArgument = "aqua",
                //         OptionalArgument = "silver"
                //     }
                // };

                // config.Settings.HelpProviderStyles?.Description?.Header = "default";
                // config.Settings.HelpProviderStyles?.Usage?.Header = "default";
                // config.Settings.HelpProviderStyles?.Examples?.Header = "default";
                // config.Settings.HelpProviderStyles?.Arguments?.Header = "default";
                // config.Settings.HelpProviderStyles?.Arguments?.RequiredArgument = "aqua";
                // config.Settings.HelpProviderStyles?.Arguments?.OptionalArgument = "silver";
                // config.Settings.HelpProviderStyles?.Options?.Header = "default";
                // config.Settings.HelpProviderStyles?.Commands?.Header = "default";

                config.SetExceptionHandler((ex, _) =>
                {
                    if (ex is CommandRuntimeException cre) AnsiConsole.MarkupLineInterpolated($"[red]Error:[/] {cre.Message}");
                    else
                    {
                        AnsiConsole.MarkupLineInterpolated($"[red]An unexpected error has occured. Please create an issue on Github.[/]\n{ex}");

#if DEBUG
                        ExceptionDispatchInfo.Capture(ex).Throw();
#else
                        Environment.Exit(1);
#endif
                    }
                    // AnsiConsole.MarkupLineInterpolated($"[red]{ex.GetType().Name}: {ex.Message}[/]");
                    // return 1;
                });

                config.AddCommand<BuildShardCommand>("build")
                      .WithDescription("Build shard project.")
                      .WithExample("build")
                      .WithExample("build", "-d", "--run");

                config.AddCommand<CompileCommand>("compile")
                      .WithDescription("Amethyst compiler. For use with individual files outside of a project.")
                      .WithExample("compile", "examples/test.ame", "-o", "datapack.zip")
                      .WithExample("compile", "tests/*.ame", "-o", "tests.zip");

                config.AddBranch("shard", cmd =>
                {
                    cmd.SetDescription("Project subcommands.");
                    cmd.AddCommand<ShardInitCommand>("init")
                       .WithDescription("Initialize a project.")
                       .WithExample("shard init");
                    cmd.AddCommand<ShardAddCommand>("add")
                       .WithDescription("Add a shard dependency.")
                       .WithExample("shard add minecraft")
                       .WithExample("shard add minecraft@26.3");
                });

                config.AddBranch("cluster", cmd =>
                {
                    cmd.SetDescription("Cluster subcommands.");
                    cmd.AddCommand<ClusterInitCommand>("init")
                       .WithDescription("Initialize a cluster.")
                       .WithExample("cluster init");
                    cmd.AddCommand<ClusterAddCommand>("add")
                       .WithDescription("Add a shard to a cluster.")
                       .WithExample("cluster add https://link.to/data_pack.zip");
                    cmd.AddCommand<ClusterClearCommand>("clear")
                       .WithDescription("Clears the cluster cache.")
                       .WithExample("cluster clear");
                });

                config.AddBranch("data", cmd =>
                {
                    cmd.SetDescription("Data subcommands.");
                    cmd.AddCommand<VersionsCommand>("versions")
                       .WithDescription("Dump supported versions and their corresponding pack formats as JSON.")
                       .WithExample("data versions");
                });

                config.AddCommand<DaemonSetupCommand>("setup")
                      .WithDescription("Amethyst runtime Minecraft server setup.")
                      .WithExample("setup", "--eula");

                config.AddCommand<DaemonRunCommand>("run")
                      .WithDescription("Run data packs in the command line.")
                      .WithExample("run", "test.zip");

                config.AddCommand<DaemonLaunchCommand>("daemon")
                      .WithDescription("Run the Amethyst runtime Minecraft server without a timeout.")
                      .WithExample("daemon")
                      .WithExample("daemon", "-c", "\"op steve\"");

                config.AddCommand<LSPCommand>("lsp")
                      .IsHidden();
            });

            return app.Run(args);
        }
    }
}