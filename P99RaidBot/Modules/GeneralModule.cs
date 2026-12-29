using Discord.Interactions;

namespace P99RaidBot.Modules;

public class GeneralModule : InteractionModuleBase<SocketInteractionContext>
{
    [SlashCommand("ping", "Check that the bot is online")]
    public Task PingAsync() => RespondAsync($"Pong! {Context.Client.Latency} ms", ephemeral: true);
}
