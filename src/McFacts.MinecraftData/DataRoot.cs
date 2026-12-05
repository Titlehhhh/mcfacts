using System;
using System.IO;
using TruePath;

namespace MinecraftData;

public sealed class DataRoot
{
    public const string RootEnvironmentVariable = "MCFACTS_DATA";

    public const string DataFolderName = "data";

    public const string DataPathsFileName = "dataPaths.json";

    private DataRoot(AbsolutePath checkoutRoot, AbsolutePath dataPath)
    {
        CheckoutRoot = checkoutRoot;
        DataPath = dataPath;
        DataPaths = new DataPathsCache(this);
    }

    public AbsolutePath CheckoutRoot { get; }

    public AbsolutePath DataPath { get; }

    public DataPathsCache DataPaths { get; }

    public static DataRoot Resolve(string? fromCli, string? fromEnvironment, string? baseDirectory = null)
    {
        var root = string.IsNullOrWhiteSpace(fromCli) ? fromEnvironment : fromCli;

        if (string.IsNullOrWhiteSpace(root))
            throw new ProtocolDataException("no data root configured");

        var absolute = Absolute(root, baseDirectory);
        var dataFolder = DataFolderNameOf(absolute);
        var dataPath = Path.Combine(absolute, dataFolder);

        List(
            dataPath,
            $"the data folder '{dataPath}' does not exist",
            "failed to list the data folder");

        var checkoutRoot = AbsolutePath.Create(absolute);
        return new DataRoot(checkoutRoot, checkoutRoot / dataFolder);
    }

    private static string Absolute(string root, string? baseDirectory)
    {
        if (Path.IsPathFullyQualified(root))
            return Path.GetFullPath(root);

        if (string.IsNullOrWhiteSpace(baseDirectory))
            throw new ProtocolDataException(
                $"the checkout root '{root}' is a relative path: pass an absolute path or a base directory");

        return Path.GetFullPath(root, baseDirectory);
    }

    private static string DataFolderNameOf(string checkoutRoot)
    {
        foreach (var entry in List(
                     checkoutRoot,
                     $"the checkout root '{checkoutRoot}' does not exist",
                     "failed to list the checkout root"))
        {
            var name = Path.GetFileName(entry);
            if (string.Equals(name, DataFolderName, StringComparison.OrdinalIgnoreCase))
                return name;
        }

        throw new ProtocolDataException(
            $"'{checkoutRoot}' does not look like a minecraft-data checkout: " +
            $"it has no '{DataFolderName}' folder");
    }

    private static string[] List(string path, string missing, string failure)
    {
        try
        {
            return Directory.GetFileSystemEntries(path);
        }
        catch (DirectoryNotFoundException exception)
        {
            throw new ProtocolDataException(missing, exception);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ProtocolDataException($"{failure} '{path}': {exception.Message}", exception);
        }
    }
}
