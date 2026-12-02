using System;
using System.IO;
using TruePath;

namespace MinecraftData;

/// <summary>
/// Locates the <c>data/</c> folder of a <c>minecraft-data</c> checkout at run time.
/// </summary>
/// <remarks>
/// The checkout is never assumed: the caller supplies the checkout root (the folder that
/// contains <c>data/</c>) explicitly, or through the <c>MCFACTS_DATA</c> environment
/// variable. Nothing about the checkout is baked in at build time.
/// </remarks>
public static class MinecraftPaths
{
    public const string RootEnvironmentVariable = "MCFACTS_DATA";

    private const string DataFolderName = "data";

    private static AbsolutePath? _dataPath;
    private static AbsolutePath? _checkoutRoot;

    /// <summary>
    /// The <c>data/</c> folder inside the minecraft-data checkout.
    /// </summary>
    /// <exception cref="InvalidOperationException">No checkout has been resolved yet.</exception>
    public static AbsolutePath DataPath =>
        _dataPath ?? throw new InvalidOperationException(
            $"No minecraft-data checkout is configured. Pass --data <checkout root> " +
            $"or set {RootEnvironmentVariable}.");

    /// <summary>
    /// The checkout root resolved by <see cref="UseDataRoot"/> (the folder that contains
    /// <c>data/</c>). Side artifacts derived from the checkout, such as a precomputed model
    /// cache, live under this folder.
    /// </summary>
    /// <exception cref="InvalidOperationException">No checkout has been resolved yet.</exception>
    public static AbsolutePath CheckoutRoot
    {
        get => _checkoutRoot ?? throw new InvalidOperationException(
            $"No minecraft-data checkout is configured. Pass --data <checkout root> " +
            $"or set {RootEnvironmentVariable}.");
    }

    /// <summary>
    /// Points the loader at a minecraft-data checkout.
    /// </summary>
    /// <param name="checkoutRoot">
    /// Root of the checkout (the folder that contains <c>data/</c>), typically from <c>--data</c>.
    /// When null or empty, <see cref="RootEnvironmentVariable"/> is used instead.
    /// </param>
    /// <exception cref="InvalidOperationException">
    /// Neither argument nor environment variable is set, or the folder has no <c>data/</c> child.
    /// </exception>
    public static void UseDataRoot(string? checkoutRoot)
    {
        var root = string.IsNullOrWhiteSpace(checkoutRoot)
            ? Environment.GetEnvironmentVariable(RootEnvironmentVariable)
            : checkoutRoot;

        if (string.IsNullOrWhiteSpace(root))
        {
            throw new InvalidOperationException(
                $"No minecraft-data checkout is configured. Pass --data <path to the checkout root " +
                $"(the folder containing data/)> or set {RootEnvironmentVariable}.");
        }

        if (!Directory.Exists(root))
        {
            throw new InvalidOperationException(
                $"The minecraft-data checkout root '{root}' does not exist.");
        }

        // TruePath 2.0's AbsolutePath.Create rejects relative paths; --data is documented as a
        // path from the shell, which may be relative to the working directory.
        var dataPath = AbsolutePath.Create(Path.GetFullPath(root)) / DataFolderName;
        if (!Directory.Exists(dataPath.Value))
        {
            throw new InvalidOperationException(
                $"'{root}' does not look like a minecraft-data checkout: it has no '{DataFolderName}' folder. " +
                $"Pass --data <the folder containing data/> instead.");
        }

        _dataPath = dataPath;
        _checkoutRoot = AbsolutePath.Create(Path.GetFullPath(root));
    }
}
