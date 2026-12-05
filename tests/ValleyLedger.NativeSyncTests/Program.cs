using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;

internal static class Program
{
    public static int Main(string[] args)
    {
        if (args.Length != 4 || args[0] != "--game-path" || args[2] != "--report")
        { Console.Error.WriteLine("Usage: --game-path <legal local installation> --report <json>"); return 2; }
        string game = Path.GetFullPath(args[1]);
        if (!File.Exists(Path.Combine(game, "Stardew Valley.dll"))) throw new DirectoryNotFoundException("Game assembly not found.");
        AssemblyLoadContext.Default.Resolving += (context, name) => Resolve(context, name, game);
        return Run(game, Path.GetFullPath(args[3]));
    }
    private static Assembly? Resolve(AssemblyLoadContext context, AssemblyName name, string game)
    {
        foreach (string directory in new[] { game, Path.Combine(game, "smapi-internal") })
        {
            string path = Path.Combine(directory, name.Name + ".dll");
            if (File.Exists(path)) return context.LoadFromAssemblyPath(path);
        }
        return null;
    }
    // Do not JIT any game types before the local assembly resolver is installed.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int Run(string game, string report) => NativeSyncChecks.Run(game, report);
}
