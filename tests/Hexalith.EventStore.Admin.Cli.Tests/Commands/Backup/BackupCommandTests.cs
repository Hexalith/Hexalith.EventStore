using System.CommandLine;

using Hexalith.EventStore.Admin.Cli.Commands.Backup;

namespace Hexalith.EventStore.Admin.Cli.Tests.Commands.Backup;

[Collection("ConsoleTests")]
public class BackupCommandTests {
    [Fact]
    public void Create_ReturnsCommandWithCorrectName() {
        var binding = GlobalOptionsBinding.Create();

        Command command = BackupCommand.Create(binding);

        command.Name.ShouldBe("backup");
    }

    [Fact]
    public void Create_HasExpectedSubcommands() {
        var binding = GlobalOptionsBinding.Create();

        Command command = BackupCommand.Create(binding);

        command.Subcommands.Count.ShouldBe(3);
        command.Subcommands.Select(c => c.Name).ShouldContain("create");
        command.Subcommands.Select(c => c.Name).ShouldContain("restore");
        command.Subcommands.Select(c => c.Name).ShouldContain("list");
        command.Subcommands.ShouldAllBe(c => c.Description!.Contains("unavailable", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Create_HasDescription() {
        var binding = GlobalOptionsBinding.Create();

        Command command = BackupCommand.Create(binding);

        command.Description.ShouldNotBeNullOrWhiteSpace();
        command.Description.ShouldContain("unavailable", Case.Insensitive);
    }

    [Theory]
    [InlineData("create", "NFR15", "7.22")]
    [InlineData("restore", "NFR15", "7.22")]
    [InlineData("list", "AD-35 / NFR15", "7.22")]
    public async Task RegisteredSubcommand_IsExplicitlyUnavailableAndReturnsError(
        string subcommand,
        string expectedArtifact,
        string expectedStory) {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        var binding = GlobalOptionsBinding.Create();
        Command command = BackupCommand.Create(binding);
        RootCommand root = new("test");
        root.Subcommands.Add(command);
        TextWriter originalError = Console.Error;
        StringWriter stderr = new();
        Console.SetError(stderr);

        try {
            int exitCode = await root.Parse(["backup", subcommand]).InvokeAsync(null, cancellationToken);

            exitCode.ShouldBe(ExitCodes.Error);
            stderr.ToString().ShouldContain("Unavailable in this release.");
            stderr.ToString().ShouldContain(expectedArtifact);
            stderr.ToString().ShouldContain(expectedStory);
            stderr.ToString().ShouldNotContain("success", Case.Insensitive);
            stderr.ToString().ShouldNotContain("completed", Case.Insensitive);
        }
        finally {
            Console.SetError(originalError);
        }
    }
}
