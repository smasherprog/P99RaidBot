using System.Reflection;
using Discord;
using Discord.Interactions;
using Discord.LibDave;
using Discord.LibDave.Binding;
using Discord.Net;
using Discord.WebSocket;
using P99RaidBot.Chain;

namespace P99RaidBot;

/// <summary>Keeps the bot connected to Discord for as long as the app runs.</summary>
public sealed class BotService(
    DiscordSocketClient client,
    InteractionService interactions,
    ChainService chains,
    IServiceProvider services,
    IConfiguration config,
    ILogger<BotService> logger) : IHostedService
{
    /// <summary>What the bot needs in a server. Used for the invite link in the log.</summary>
    private const GuildPermission InvitePermissions =
        GuildPermission.ViewChannel | GuildPermission.SendMessages | GuildPermission.SendMessagesInThreads
        | GuildPermission.Connect | GuildPermission.Speak;

    private bool _started;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var token = config["Discord:Token"];
        if (string.IsNullOrWhiteSpace(token))
        {
            throw new InvalidOperationException(
                "Discord:Token is not set. Locally, use 'dotnet user-secrets'. On a server, set the Discord__Token environment variable.");
        }

        client.Log += LogAsync;
        interactions.Log += LogAsync;
        Dave.SetLogSink(LogEncryption);
        client.Ready += OnReadyAsync;
        client.InteractionCreated += OnInteractionAsync;
        interactions.InteractionExecuted += OnInteractionExecutedAsync;

        await interactions.AddModulesAsync(Assembly.GetExecutingAssembly(), services);

        // Discord.Net reconnects by itself after a dropped connection.
        await client.LoginAsync(TokenType.Bot, token);
        await client.StartAsync();
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        chains.PrepareToShutDown();
        await client.StopAsync();
        await client.LogoutAsync();
    }

    private async Task OnReadyAsync()
    {
        // Ready fires again after some reconnects, but this only needs doing once.
        if (_started)
        {
            return;
        }

        // Rejoin voice first, so a problem registering commands can't stop it.
        _started = true;
        chains.RestoreAll();
        await interactions.RegisterCommandsGloballyAsync();
        await RemoveServerCommandsAsync();

        logger.LogInformation(
            "{Bot} version {Version} is ready in {Count} server(s). Invite it with https://discord.com/oauth2/authorize?client_id={Id}&scope=bot+applications.commands&permissions={Permissions}",
            client.CurrentUser, BotVersion.Current.Number, client.Guilds.Count, client.CurrentUser.Id, (ulong)InvitePermissions);
    }

    /// <summary>
    /// Removes commands that belong to a single server. This bot registers its commands for every server at once, which
    /// replaces the previous list, but an older version also left some in individual servers.
    /// </summary>
    private async Task RemoveServerCommandsAsync()
    {
        foreach (var guild in client.Guilds)
        {
            try
            {
                var old = await guild.GetApplicationCommandsAsync();
                if (old.Count > 0)
                {
                    await guild.DeleteApplicationCommandsAsync();
                    logger.LogInformation(
                        "Removed old commands from {Server}: {Commands}", guild.Name, string.Join(", ", old.Select(c => c.Name)));
                }
            }
            catch (HttpException ex)
            {
                logger.LogWarning(ex, "Could not remove old commands from {Server}", guild.Name);
            }
        }
    }

    private async Task OnInteractionAsync(SocketInteraction interaction) =>
        await interactions.ExecuteCommandAsync(new SocketInteractionContext(client, interaction), services);

    private async Task OnInteractionExecutedAsync(ICommandInfo? command, IInteractionContext context, Discord.Interactions.IResult result)
    {
        if (result.IsSuccess)
        {
            return;
        }

        logger.LogError("Command {Command} failed: {Error} {Reason}", command?.Name, result.Error, result.ErrorReason);

        const string message = "Something went wrong running that command.";
        if (context.Interaction.HasResponded)
        {
            await context.Interaction.FollowupAsync(message, ephemeral: true);
        }
        else
        {
            await context.Interaction.RespondAsync(message, ephemeral: true);
        }
    }

    /// <summary>The encryption library dumps every handshake to the console by default. Keep only real problems.</summary>
    private void LogEncryption(LoggingSeverity severity, string file, int line, string message)
    {
        if (severity is LoggingSeverity.Warning or LoggingSeverity.Error)
        {
            logger.LogWarning("[Encryption] {Message}", message);
        }
    }

    private Task LogAsync(LogMessage message)
    {
        var level = message.Severity switch
        {
            LogSeverity.Critical => LogLevel.Critical,
            LogSeverity.Error => LogLevel.Error,
            LogSeverity.Warning => LogLevel.Warning,
            LogSeverity.Info => LogLevel.Information,
            LogSeverity.Verbose => LogLevel.Debug,
            _ => LogLevel.Trace
        };

        logger.Log(level, message.Exception, "[{Source}] {Message}", message.Source, message.Message);
        return Task.CompletedTask;
    }
}
