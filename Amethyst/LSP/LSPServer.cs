using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using Amethyst.Cli.Shards;
using Amethyst.LSP.Handlers;
using EmmyLua.LanguageServer.Framework.Protocol.Message.Client.ShowMessage;
using EmmyLua.LanguageServer.Framework.Protocol.Model;
using EmmyLua.LanguageServer.Framework.Protocol.Model.Diagnostic;
using EmmyLua.LanguageServer.Framework.Server;
using Geode.Errors;
using GlobExpressions;

// ReSharper disable MethodHasAsyncOverload

namespace Amethyst.LSP
{
    public class LSPServer
    {
        public readonly ConcurrentDictionary<string, (Compiler Compiler, LSPFileHandler Handler)> Shards = [];
        public LanguageServer LS { get; private set; } = null!;
        public DocumentUri Root { get; private set; }
        public string CoreLibPath { get; private set; } = "";

        public async Task Run(int? port, CancellationToken cancellationToken)
        {
            Stream input;
            Stream output;

            if (port is not null)
            {
                var tcpServer = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                var ipAddress = new IPAddress(new byte[] { 127, 0, 0, 1 });
                EndPoint endPoint = new IPEndPoint(ipAddress, port.Value);
                tcpServer.Bind(endPoint);
                tcpServer.Listen(1);

                var languageClientSocket = await tcpServer.AcceptAsync(cancellationToken);
                var networkStream = new NetworkStream(languageClientSocket);
                input = networkStream;
                output = networkStream;
            }
            else
            {
                input = Console.OpenStandardInput();
                output = Console.OpenStandardOutput();
            }

            LS = LanguageServer.From(input, output);
            LS.AddHandler(new TextDocumentHandler(this));
            LS.AddHandler(new CompletionHandler(this));
            LS.AddHandler(new HoverHandler(this));

            LS.OnInitialize((initParams, info) =>
            {
                info.Name = "Amethyst";
                info.Version = Utils.GetFormattedVersion();

                var compiler = new Compiler(new BuildShardSettings());
                CoreLibPath = compiler.CoreLibPath;

                if (initParams.RootUri is not null) Root = initParams.RootUri.Value;
                return Task.CompletedTask;
            });

            LS.OnInitialized(async _ =>
            {
                await InitializeShards();
                Console.Error.WriteLine($"Initialized into {Root}");
            });

            await LS.Run();
        }

        public async Task InitializeShards()
        {
            try
            {
                foreach (var i in Glob.Files(Root.FileSystemPath, "**/*shard.json"))
                {
                    if (Path.GetDirectoryName(Path.Join(Root.FileSystemPath, i)) is { } shardPath) Environment.CurrentDirectory = shardPath;
                    else
                    {
                        await LS.Client.ShowMessage(new()
                        {
                            Type = MessageType.Error,
                            Message = $"Unable to set shard path for {i}"
                        });
                        continue;
                    }

                    if (!ProjectDefinition.Deserialize(i, out var project, false))
                    {
                        await LS.Client.ShowMessage(new()
                        {
                            Type = MessageType.Error,
                            Message = $"Unable to load shard at {i}"
                        });
                        continue;
                    }

                    var settings = new BuildShardSettings();
                    project.SetupSettings(settings);

                    var compiler = new Compiler(settings);
                    var fileHandler = Shards.TryGetValue(i, out var ret) ? ret.Handler : new(CoreLibPath, shardPath);
                    fileHandler.Prepare();
                    compiler.FileHandler = fileHandler;

                    if (compiler.Compile(lspMode: true))
                    {
                        compiler.IR.Compile();
                        Shards[i] = (compiler, fileHandler);
                    }
                    else if (!Shards.ContainsKey(i)) Shards[i] = (compiler, fileHandler);

                    var errors = new Dictionary<string, List<Diagnostic>>();

                    foreach (var error in compiler.Errors)
                    {
                        if (error is EmptyGeodeError) continue;

                        if (!errors.TryGetValue(error.Location.Start.File, out var diagnostics))
                        {
                            diagnostics = [];
                            errors[error.Location.Start.File] = diagnostics;
                        }

                        diagnostics.Add(new()
                        {
                            Message = error.Message,
                            Range = error.Location.ToLSP(),
                            Severity = DiagnosticSeverity.Error,
                            Source = "amethyst"
                        });
                    }

                    foreach (var (file, _) in fileHandler.Files)
                    {
                        if (!errors.TryGetValue(file, out var diagnostics)) diagnostics = [];

                        var realPath = file;
                        // Should probably change to a better check
                        if (!Path.IsPathRooted(realPath)) realPath = Path.Join(shardPath, realPath);

                        await LS.Client.PublishDiagnostics(new()
                        {
                            Uri = new(new(realPath)),
                            Diagnostics = diagnostics
                        });
                    }
                }
            }
            catch (Exception e)
            {
                await LS.Client.ShowMessage(new()
                {
                    Type = MessageType.Error,
                    Message = $"Unhandled exception: {e.Message}"
                });

                Console.Error.WriteLine(e.Message);
                Console.Error.WriteLine(e.StackTrace);
            }
        }
    }
}