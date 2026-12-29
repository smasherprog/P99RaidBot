using Discord;
using P99RaidBot.Audio;

namespace P99RaidBot.Chain;

/// <summary>Draws the panel of buttons for a server's current state.</summary>
public static class ChainPanel
{
    public const string NumberId = "chain:number:";
    public const string StartId = "chain:start";
    public const string StopId = "chain:stop";
    public const string PauseId = "chain:pause";
    public const string ResumeId = "chain:resume";
    public const string JoinId = "chain:join";
    public const string LeaveId = "chain:leave";
    public const string DelayId = "chain:delay";
    public const string SpeakerId = "chain:speaker";

    private const int ButtonsPerRow = 5;

    public static MessageComponent Build(ChainState state)
    {
        var inVoice = state.VoiceChannelId is not null;
        var panel = new ComponentBuilderV2().WithTextDisplay("## CH Chain Metronome");

        foreach (var numbers in Enumerable.Range(1, ChainState.NumberCount).Chunk(ButtonsPerRow))
        {
            var row = new ActionRowBuilder();
            foreach (var number in numbers)
            {
                var style = state.Numbers.Contains(number) ? ButtonStyle.Success : ButtonStyle.Danger;
                row.WithButton($"{number:000}", $"{NumberId}{number}", style, disabled: !inVoice);
            }

            panel.WithActionRow(row);
        }

        // Each side of a toggle has its own ID. If two people press Start at once, the second press is still
        // a Start and does nothing, where a shared ID would make it a Stop.
        var controls = new ActionRowBuilder();
        _ = state.IsRunning
            ? controls.WithButton("Stop", StopId, ButtonStyle.Danger)
            : controls.WithButton("Start", StartId, ButtonStyle.Success, disabled: !inVoice);
        _ = state.IsPaused
            ? controls.WithButton("Resume", ResumeId, ButtonStyle.Success)
            : controls.WithButton("Pause", PauseId, ButtonStyle.Primary, disabled: !state.IsRunning);
        _ = inVoice
            ? controls.WithButton("Leave Voice", LeaveId, ButtonStyle.Secondary)
            : controls.WithButton("Join Voice", JoinId, ButtonStyle.Success);
        panel.WithActionRow(controls);

        var delays = new SelectMenuBuilder().WithCustomId(DelayId);
        for (var seconds = 1; seconds <= ChainState.MaxDelaySeconds; seconds++)
        {
            delays.AddOption($"{seconds} sec", $"{seconds}", isDefault: seconds == state.DelaySeconds);
        }

        panel.WithActionRow(new ActionRowBuilder().WithSelectMenu(delays));

        // This brings the panel to 39 parts. Discord allows 40 in one message.
        var speakers = new SelectMenuBuilder().WithCustomId(SpeakerId);
        foreach (var speaker in Speakers.All)
        {
            speakers.AddOption(speaker.Name, speaker.Id, isDefault: speaker.Id == state.Speaker);
        }

        panel.WithActionRow(new ActionRowBuilder().WithSelectMenu(speakers));
        return panel.Build();
    }
}
