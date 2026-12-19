using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Amethyst.Cli.Daemon;
using Datapack.Net.Pack;
using Datapack.Net.Reader;
using Geode;
using Geode.Errors;
using Spectre.Console;
using Tmds.Utils;

namespace Amethyst.Daemon
{
    public static partial class Runner
    {
        public static int RunDatapack(DaemonRunOptions settings, IFileHandler handler)
        {
            if (Server.GetConfig() is null) return 1;

            foreach (var i in settings.Datapacks)
            {
                if (!Path.Exists(i))
                {
                    AnsiConsole.MarkupLineInterpolated($"[red]Could not find datapack \"{i}\"[/]");
                    return 1;
                }
            }

            // Bad windows :(
#if !DEBUG
			if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
			{
				Rcon.StopServer();

				while (Rcon.IsServerRunning())
				{
					Thread.Sleep(100);
				}
			}
#endif

            Server.RemoveDatapack();

            if (!Rcon.IsServerRunning())
            {
                if (!AnsiConsole.Status().Spinner(Spinner.Known.BouncingBar).SpinnerStyle(Style.Parse("gold1"))
                                .StartAsync("[gold1]Starting Minecraft server[/]", async _ =>
                                {
                                    if (Environment.ProcessPath is null)
                                    {
                                        AnsiConsole.MarkupLine("[red]Error spawning server daemon process. Could not locate process path[/]");
                                        return false;
                                    }

                                    if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                                    {
                                        var thread = new Thread(() => Server.StartServer()) { IsBackground = true };

                                        thread.Start();

                                        AppDomain.CurrentDomain.ProcessExit += (_, _) => Rcon.StopServer();
                                    }
                                    else ExecFunction.Start(() => Server.StartServer(timeout: true));

                                    const int delay = 100; // Wait for 15 seconds
                                    for (var i = 0; i < 15000 / delay; i++)
                                    {
                                        if (Rcon.IsServerRunning()) return true;

                                        await Task.Delay(delay);
                                    }

                                    AnsiConsole.MarkupLine("[red]Error spawning server daemon process[/]");
                                    return false;
                                }).GetAwaiter().GetResult())
                    return 1;
            }

            Directory.CreateDirectory(Path.Combine(Server.ServerFolder, "world", "datapacks"));

            foreach (var (index, pack) in settings.Datapacks.Index())
            {
                if (File.Exists(pack))
                {
                    if (Path.GetExtension(pack) != ".zip")
                    {
                        AnsiConsole.MarkupLineInterpolated($"[red]Invalid datapack \"{pack}\"[/]");
                        return 1;
                    }

                    File.Copy(pack, Server.DatapackLocation(index) + ".zip", true);
                    //ZipFile.ExtractToDirectory(settings.Datapack, Server.DatapackLocation);
                }
                else
                {
                    foreach (var dir in Directory.GetDirectories(pack, "*", SearchOption.AllDirectories))
                    {
                        Directory.CreateDirectory(dir.Replace(pack, Server.DatapackLocation(index)));
                    }

                    foreach (var file in Directory.GetFiles(pack, "*", SearchOption.AllDirectories))
                    {
                        File.Copy(file, file.Replace(pack, Server.DatapackLocation(index)));
                    }
                }
            }

            using var log = new FileStream(Server.LogLocation, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            log.Seek(0, SeekOrigin.End);

            using var stream = new StreamReader(log);

            using var rcon = new Rcon("localhost", Rcon.GetPort());
            rcon.Login(Rcon.PASSWORD);
            rcon.SendCommand("reload");

            var lastFailedFunction = "";

            var datapack = new DatapackReaderHandler(settings.Datapacks);

            while (true)
            {
                if (stream.ReadLine() is { } msg)
                {
                    var logMatch = TellrawLoggerLookup().Match(msg);
                    if (logMatch.Success)
                    {
                        msg = logMatch.Groups[1].Value;
                        if (msg == "[exit]") break;

                        AnsiConsole.WriteLine(msg);
                        continue;
                    }

                    var errorMatch = GenericErrorLookup().Match(msg);
                    if (errorMatch.Success)
                    {
                        var failedFunctionMatch = FailedFunctionLookup().Match(errorMatch.Groups[1].Value);
                        if (failedFunctionMatch.Success)
                        {
                            lastFailedFunction = failedFunctionMatch.Groups[1].Value;
                            continue;
                        }

                        AnsiConsole.MarkupLineInterpolated($"[red]Error: {errorMatch.Groups[1].Value}[/]");
                        continue;
                    }

                    var limitMatch = ExecutionLimitErrorLookup().Match(msg);
                    if (limitMatch.Success)
                    {
                        AnsiConsole.MarkupLine("[red]Command execution limit reached[/]");
                        break;
                    }

                    var parseErrorMatch = ParseErrorLookup().Match(msg);
                    if (parseErrorMatch.Success)
                    {
                        try
                        {
                            var line = int.Parse(parseErrorMatch.Groups[1].Value);
                            var column = int.Parse(parseErrorMatch.Groups[2].Value) + 1;
                            var file = DatapackReader.PathFor<Functions>(lastFailedFunction);
                            var srcLoc = new LocationRange(new(file, line, column));

                            var mcfunction = datapack.GetFile(file).Split('\n');
                            LocationRange? mapLoc = null;

                            for (var i = 0; i < line; i++)
                            {
                                if (mcfunction[i].StartsWith('#')) mapLoc = LocationRange.From(mcfunction[i][1..], handler);
                            }

                            if (mapLoc is null)
                            {
                                new CompilerMessenger(Color.Red)
                                    .Header($"Error loading [yellow]{lastFailedFunction}[/] ([grey underline]{srcLoc}[/])")
                                    .AddCode(datapack, srcLoc)
                                    .Final().AddContent("Syntax error: [turquoise2]Could not parse command[/]");
                            }
                            else
                            {
                                new CompilerMessenger(Color.Red)
                                    .Header(
                                        $"Error loading [yellow]{lastFailedFunction}[/] ([grey underline]{srcLoc}[/])")
                                    .AddCode(datapack, srcLoc)
                                    .AddContent("Syntax error: [turquoise2]Could not parse command[/]")
                                    .AddContent("")
                                    .AddContent($"[green]Source at [underline]{mapLoc.Value}[/][/]")
                                    .AddCode(handler, mapLoc.Value, true);
                            }
                        }
                        catch (Exception e)
                        {
                            AnsiConsole.MarkupLineInterpolated($"[orange1]Error getting sources for {lastFailedFunction}: {e.Message}[/]");
                            throw;
                        }
                    }
                }
                else
                {
                    Thread.Sleep(100);
                    log.Position = stream.BaseStream.Position;
                }
            }

            return 0;
        }

        [GeneratedRegex(@"(?:\[\d+:\d+:\d+\] \[Server thread/INFO\] \(TellrawLogger\) )([^\n]*)")]
        private static partial Regex TellrawLoggerLookup();

        [GeneratedRegex(@"(?:\[\d+:\d+:\d+\] \[Server thread/ERROR\] \(Minecraft\) )([^\n]*)")]
        private static partial Regex GenericErrorLookup();

        [GeneratedRegex(@"\[\d+:\d+:\d+\] \[Server thread/INFO\] \(Minecraft\) Command execution stopped due to limit ([^\n]*)")]
        private static partial Regex ExecutionLimitErrorLookup();

        [GeneratedRegex(@"java\.util\.concurrent\.CompletionException: java\.lang\.IllegalArgumentException:.*?line (\d+).*?position (\d+)")]
        private static partial Regex ParseErrorLookup();

        [GeneratedRegex(@"Failed to load function (.*)")]
        private static partial Regex FailedFunctionLookup();
    }
}