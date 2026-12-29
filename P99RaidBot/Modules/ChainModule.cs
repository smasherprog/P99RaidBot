using Discord;
using Discord.Interactions;
using Discord.Net;
using Discord.WebSocket;
using P99RaidBot.Chain;

namespace P99RaidBot.Modules;

[CommandContextType(InteractionContextType.Guild)]
public class ChainModule(ChainService chains) : InteractionModuleBase<SocketInteractionContext>
{
    [SlashCommand("setup", "Choose the channel or thread where the raid bot keeps its CH chain panel")]
    // Discord hides the command from everyone else. A server can change who sees it under Server Settings > Integrations.
    [DefaultMemberPermissions(GuildPermission.ManageGuild)]
    public async Task SetupAsync(
        [Summary("channel", "The channel or thread to use. Leave empty to use this one.")]
        [ChannelTypes(ChannelType.Text, ChannelType.PublicThread, ChannelType.PrivateThread)]
        ITextChannel? channel = null)
    {
        await DeferAsync(ephemeral: true);

        // Discord doesn't tell the bot about private threads it hasn't been added to.
        if ((channel ?? (IMessageChannel?)Context.Channel) is not { } target)
        {
            await FollowupAsync(
                $"I can't see this thread yet. Mention {Context.Client.CurrentUser.Mention} in it to add me, then run **/setup** again.",
                ephemeral: true);
            return;
        }

        if (!((SocketGuildUser)Context.User).GetPermissions((IGuildChannel)target).ViewChannel)
        {
            await FollowupAsync("You don't have access to that channel.", ephemeral: true);
            return;
        }

        try
        {
            await chains.MovePanelAsync(Context.Guild.Id, target);
            await FollowupAsync($"Done. The CH chain panel is in <#{target.Id}>.", ephemeral: true);
        }
        catch (HttpException ex)
        {
            await FollowupAsync(
                $"I couldn't post in <#{target.Id}>. Check that I have **View Channel** and **Send Messages** there "
                + $"(**Send Messages in Threads** for a thread). Discord said: {ex.Reason ?? ex.Message}",
                ephemeral: true);
        }
    }

    [SlashCommand("remove", "Take the CH chain panel away until someone runs /setup again")]
    [DefaultMemberPermissions(GuildPermission.ManageGuild)]
    public async Task RemoveAsync()
    {
        await DeferAsync(ephemeral: true);
        await FollowupAsync(await chains.RemovePanelAsync(Context.Guild.Id), ephemeral: true);
    }

    [ComponentInteraction(ChainPanel.NumberId + "*")]
    public Task NumberAsync(int number) => ChangeAsync(session => Task.FromResult(session.ToggleNumber(number)));

    [ComponentInteraction(ChainPanel.DelayId)]
    public Task DelayAsync(string[] values) => ChangeAsync(session =>
    {
        session.SetDelay(int.Parse(values[0]));
        return Task.FromResult<string?>(null);
    });

    [ComponentInteraction(ChainPanel.SpeakerId)]
    public Task SpeakerAsync(string[] values) => ChangeAsync(session =>
    {
        session.SetSpeaker(values[0]);
        return Task.FromResult<string?>(null);
    });

    [ComponentInteraction(ChainPanel.StartId)]
    public Task StartAsync() => ChangeAsync(session => Task.FromResult(session.Start()));

    [ComponentInteraction(ChainPanel.StopId)]
    public Task StopAsync() => ChangeAsync(session =>
    {
        session.Stop();
        return Task.FromResult<string?>(null);
    });

    [ComponentInteraction(ChainPanel.PauseId)]
    public Task PauseAsync() => ChangeAsync(session =>
    {
        session.Pause();
        return Task.FromResult<string?>(null);
    });

    [ComponentInteraction(ChainPanel.ResumeId)]
    public Task ResumeAsync() => ChangeAsync(session =>
    {
        session.Resume();
        return Task.FromResult<string?>(null);
    });

    [ComponentInteraction(ChainPanel.LeaveId)]
    public Task LeaveAsync() => ChangeAsync(async session =>
    {
        await session.LeaveAsync();
        return null;
    });

    [ComponentInteraction(ChainPanel.JoinId)]
    public Task JoinAsync() => ChangeAsync(async session =>
    {
        if ((Context.User as SocketGuildUser)?.VoiceChannel is not { } channel)
        {
            return "Join a voice channel first, then press **Join Voice** and I'll come to you.";
        }

        var permissions = Context.Guild.CurrentUser.GetPermissions(channel);
        if (!permissions.ViewChannel || !permissions.Connect || !permissions.Speak)
        {
            return $"I need the **View Channel**, **Connect** and **Speak** permissions in <#{channel.Id}>.";
        }

        if (channel is SocketStageChannel)
        {
            return "I can't speak in stage channels. Please use a normal voice channel.";
        }

        return await session.JoinAsync(channel.Id);
    });

    /// <summary>Applies a button press, then redraws the panel.</summary>
    private async Task ChangeAsync(Func<ChainSession, Task<string?>> change)
    {
        // Discord needs an answer within 3 seconds, and joining voice can take longer.
        await DeferAsync();

        var session = chains.Get(Context.Guild.Id);
        using var _ = await session.LockAsync();
        if (((SocketMessageComponent)Context.Interaction).Message.Id != session.State.PanelMessageId)
        {
            await FollowupAsync("This panel is out of date. Use the newest one, or run **/setup** to make a new one.", ephemeral: true);
            return;
        }

        var problem = await change(session);
        await ModifyOriginalResponseAsync(m => m.Components = ChainPanel.Build(session.State));
        if (problem is not null)
        {
            await FollowupAsync(problem, ephemeral: true);
        }
    }
}
