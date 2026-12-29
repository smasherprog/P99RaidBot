using Discord;
using Discord.Interactions;
using P99RaidBot.Audio;
using P99RaidBot.Chain;

namespace P99RaidBot.Modules;

[CommandContextType(InteractionContextType.Guild)]
public class HelpModule(ChainService chains) : InteractionModuleBase<SocketInteractionContext>
{
    [SlashCommand("help", "Show what the bot can do and how to use it")]
    public Task HelpAsync() =>
        RespondAsync(embed: Build(chains.Get(Context.Guild.Id).State.PanelChannelId), ephemeral: true);

    /// <summary>The help text. Update it whenever a button or command changes.</summary>
    public static Embed Build(ulong? panelChannelId) => new EmbedBuilder()
        .WithTitle("CH Chain Metronome")
        .WithDescription(
            "I join your voice channel and call out numbers on a steady beat, so each cleric knows when to cast.\n\n"
            + (panelChannelId is { } id
                ? $"The panel is in <#{id}>. Anyone who can see it can use it."
                : "There's no panel here yet. Someone with the **Manage Server** permission needs to run **/setup**."))
        .AddField("Quick start",
            "1. Join a voice channel.\n"
            + "2. Press **Join Voice** and I'll come to you.\n"
            + "3. Press the numbers you want in the chain, so they turn green.\n"
            + "4. Press **Start**.")
        .AddField($"Numbers 001 to {ChainState.NumberCount:000}",
            "Green is in the chain and red is out. I call the green ones from lowest to highest, then start over. "
            + "You can change them at any time, even while the chain is running.")
        .AddField("Buttons",
            "**Start / Stop**: Stop ends the chain and turns every number red.\n"
            + "**Pause / Resume**: Pause goes quiet but keeps everything. Resume carries on with the next number.\n"
            + "**Join Voice / Leave Voice**: Leaving turns every number red. I have to leave before I can join another channel.")
        .AddField("Dropdowns",
            $"**Delay**: 1 to {ChainState.MaxDelaySeconds} seconds from the start of one number to the start of the next. "
            + $"It's {ChainState.DefaultDelaySeconds} unless you change it.\n"
            + $"**Voice**: {string.Join(", ", Speakers.All.Select(s => s.Name))}.\n"
            + "You can change both while the chain is running.")
        .AddField("Commands",
            "**/help**: Shows this message.\n"
            + "**/setup**: Puts the panel in a channel or thread, or moves it. Needs the **Manage Server** permission.\n"
            + "**/remove**: Takes the panel away and leaves voice until someone runs /setup again. Delay and voice are kept. Needs the **Manage Server** permission.\n"
            + "**/version**: Shows which version is running and when it was deployed.\n"
            + "**/ping**: Checks that I'm online.")
        .AddField("Good to know",
            "• Each server has its own panel and one chain at a time.\n"
            + "• If I restart during a chain, I rejoin and start again from the lowest green number, as long as someone is still in the voice channel.\n"
            + "• If the panel gets deleted, I post a new one.")
        .Build();
}
