namespace SnakeGame;

internal static class MainClass
{
    private static async Task<int> Main(string[] args) =>
        await new Cli(ConfigStore.Default(), Console.Out, Console.Error, Console.In).RunAsync(args);
}
