using System;
using System.IO;
using TruePath;

namespace MinecraftData;

/// <summary>
/// A resolved <c>minecraft-data</c> checkout: the folder that contains <c>data/</c> and the
/// <c>data/</c> folder itself.
/// </summary>
/// <remarks>
/// A checkout is a value, not process-wide state: two checkouts can be open in one process, and
/// every loader takes the one it should read as a parameter. <see cref="Resolve"/> is the only
/// place that knows the rules — command-line argument first, then the environment variable, an
/// absolute path, and the shape of a checkout.
/// </remarks>
public sealed class DataRoot
{
    /// <summary>Environment variable naming the checkout root when <c>--data</c> is absent.</summary>
    public const string RootEnvironmentVariable = "MCFACTS_DATA";

    /// <summary>The child folder of the checkout that holds the protocol facts.</summary>
    private const string DataFolderName = "data";

    private DataRoot(AbsolutePath checkoutRoot, AbsolutePath dataPath)
    {
        CheckoutRoot = checkoutRoot;
        DataPath = dataPath;
    }

    /// <summary>
    /// Root of the checkout (the folder that contains <c>data/</c>). Side artifacts derived from
    /// the checkout, such as a precomputed model cache, live under this folder.
    /// </summary>
    public AbsolutePath CheckoutRoot { get; }

    /// <summary>The <c>data/</c> folder inside the checkout.</summary>
    public AbsolutePath DataPath { get; }

    /// <summary>
    /// Resolves a checkout from the command-line value and the environment variable.
    /// </summary>
    /// <param name="fromCli">The <c>--data</c> value; wins over the environment variable.</param>
    /// <param name="fromEnvironment">The <see cref="RootEnvironmentVariable"/> value.</param>
    /// <exception cref="ProtocolDataException">
    /// Neither source is set, the root does not exist, or it has no <c>data/</c> folder.
    /// </exception>
    public static DataRoot Resolve(string? fromCli, string? fromEnvironment)
    {
        var root = string.IsNullOrWhiteSpace(fromCli) ? fromEnvironment : fromCli;

        if (string.IsNullOrWhiteSpace(root))
            throw new ProtocolDataException("no data root configured");

        if (!Directory.Exists(root))
            throw new ProtocolDataException($"the checkout root '{root}' does not exist");

        // TruePath 2.0's AbsolutePath.Create rejects relative paths; --data is documented as a
        // path from the shell, which may be relative to the working directory.
        var checkoutRoot = AbsolutePath.Create(Path.GetFullPath(root));
        var dataPath = checkoutRoot / DataFolderName;

        if (!Directory.Exists(dataPath.Value))
            throw new ProtocolDataException(
                $"'{root}' does not look like a minecraft-data checkout: it has no '{DataFolderName}' folder");

        return new DataRoot(checkoutRoot, dataPath);
    }
}
