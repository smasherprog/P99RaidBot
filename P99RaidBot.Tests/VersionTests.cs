using P99RaidBot.Modules;

namespace P99RaidBot.Tests;

public class VersionTests
{
    private static readonly DateTimeOffset Noon = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);

    [Fact]
    public void Shows_the_version_and_when_it_was_deployed_and_restarted()
    {
        Assert.Equal(
            "**Version 20261228.3** (commit 801a82f)\nDeployed <t:1800000000:F> (<t:1800000000:R>)\nLast restarted <t:1800000060:F> (<t:1800000060:R>)",
            GeneralModule.DescribeVersion(new BotVersion("20261228.3", "801a82f", Noon), Noon.AddMinutes(1)));
    }

    [Fact]
    public void A_local_build_has_no_deploy_time()
    {
        Assert.Equal(
            "**Version local build**\nLast restarted <t:1800000000:F> (<t:1800000000:R>)",
            GeneralModule.DescribeVersion(new BotVersion("local build", null, null), Noon));
    }

    [Fact]
    public void The_build_fills_in_the_version()
    {
        // Azure Pipelines sets this while it builds and tests.
        var buildNumber = Environment.GetEnvironmentVariable("BUILD_BUILDNUMBER");

        Assert.Equal(buildNumber ?? "local build", BotVersion.Current.Number);
        Assert.Equal(buildNumber is not null, BotVersion.Current.Built is not null);
    }
}
