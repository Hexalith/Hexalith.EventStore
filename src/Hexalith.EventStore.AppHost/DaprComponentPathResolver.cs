namespace Hexalith.EventStore.AppHost;

/// <summary>
/// Resolves and validates canonical tracked DAPR configuration and component paths
/// anchored strictly to the approved AppHost <c>DaprComponents</c> directory tree.
/// </summary>
internal static class DaprComponentPathResolver
{
    /// <summary>
    /// Resolves the canonical AppHost <c>DaprComponents</c> root directory.
    /// </summary>
    /// <param name="appHostDirectory">The Aspire AppHost project directory, if known.</param>
    /// <returns>The canonical full path of the <c>DaprComponents</c> root directory.</returns>
    public static string ResolveDaprComponentsRoot(string? appHostDirectory = null)
    {
        string[] candidates =
        [
            string.IsNullOrWhiteSpace(appHostDirectory)
                ? string.Empty
                : Path.Combine(appHostDirectory, "DaprComponents"),
            Path.Combine(Directory.GetCurrentDirectory(), "DaprComponents"),
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "DaprComponents")),
        ];

        foreach (string candidate in candidates)
        {
            if (string.IsNullOrWhiteSpace(candidate))
            {
                continue;
            }

            string fullPath = Path.GetFullPath(candidate);
            if (Directory.Exists(fullPath))
            {
                return ResolveRealDirectoryPath(fullPath);
            }
        }

        string expected = string.IsNullOrWhiteSpace(appHostDirectory)
            ? Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "DaprComponents"))
            : Path.GetFullPath(Path.Combine(appHostDirectory, "DaprComponents"));
        throw new DirectoryNotFoundException(
            $"Resource 'apphost' option 'DaprComponents': approved DAPR components directory not found at '{expected}'.");
    }

    /// <summary>
    /// Resolves either an explicitly configured DAPR YAML path or the canonical default file
    /// inside the approved <paramref name="daprComponentsRoot"/> directory, validating existence,
    /// readability, and confinement within the approved tree.
    /// </summary>
    /// <param name="daprComponentsRoot">The canonical <c>DaprComponents</c> root directory.</param>
    /// <param name="configuredPath">Optional explicit path from configuration.</param>
    /// <param name="defaultFileName">The tracked default file name inside <c>DaprComponents</c>.</param>
    /// <param name="resourceName">The owning Aspire resource name for diagnostics.</param>
    /// <param name="optionName">The configuration option name for diagnostics.</param>
    /// <returns>The canonical validated file path.</returns>
    public static string ResolveConfiguredOrDefaultPath(
        string daprComponentsRoot,
        string? configuredPath,
        string defaultFileName,
        string resourceName,
        string optionName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(daprComponentsRoot);
        ArgumentException.ThrowIfNullOrWhiteSpace(defaultFileName);
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceName);
        ArgumentException.ThrowIfNullOrWhiteSpace(optionName);

        if (configuredPath is not null && configuredPath.Length > 0 && string.IsNullOrWhiteSpace(configuredPath))
        {
            throw new ArgumentException(
                $"Resource '{resourceName}' option '{optionName}': DAPR path must not be whitespace-only (expected canonical file under '{daprComponentsRoot}').",
                optionName);
        }

        string targetPath = string.IsNullOrWhiteSpace(configuredPath)
            ? defaultFileName
            : configuredPath.Trim();

        return ResolveCanonicalPath(daprComponentsRoot, targetPath, resourceName, optionName);
    }

    /// <summary>
    /// Resolves and validates a tracked DAPR YAML path strictly inside <paramref name="daprComponentsRoot"/>.
    /// Rejects traversal, symlink escapes outside the approved tree, missing files, and unreadable files.
    /// </summary>
    /// <param name="daprComponentsRoot">The canonical <c>DaprComponents</c> root directory.</param>
    /// <param name="pathOrFileName">A file name relative to <c>DaprComponents</c> or an explicit path inside it.</param>
    /// <param name="resourceName">The owning Aspire resource name for diagnostics.</param>
    /// <param name="optionName">The configuration option name for diagnostics.</param>
    /// <returns>The canonical validated file path.</returns>
    public static string ResolveCanonicalPath(
        string daprComponentsRoot,
        string pathOrFileName,
        string resourceName,
        string optionName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(daprComponentsRoot);
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceName);
        ArgumentException.ThrowIfNullOrWhiteSpace(optionName);

        if (string.IsNullOrWhiteSpace(pathOrFileName))
        {
            throw new ArgumentException(
                $"Resource '{resourceName}' option '{optionName}': DAPR file path must not be empty (expected canonical file under '{daprComponentsRoot}').",
                optionName);
        }

        string canonicalRoot = ResolveRealDirectoryPath(Path.GetFullPath(daprComponentsRoot));
        if (!Directory.Exists(canonicalRoot))
        {
            throw new DirectoryNotFoundException(
                $"Resource '{resourceName}' option '{optionName}': approved DAPR components root '{canonicalRoot}' does not exist.");
        }

        string trimmed = pathOrFileName.Trim();
        string fullCandidate = Path.IsPathRooted(trimmed)
            ? Path.GetFullPath(trimmed)
            : Path.GetFullPath(Path.Combine(canonicalRoot, trimmed));

        if (!IsPathWithinRoot(canonicalRoot, fullCandidate))
        {
            throw new InvalidDataException(
                $"Resource '{resourceName}' option '{optionName}': path '{pathOrFileName}' resolves to '{fullCandidate}', which escapes approved DAPR components tree '{canonicalRoot}'.");
        }

        if (!File.Exists(fullCandidate))
        {
            throw new FileNotFoundException(
                $"Resource '{resourceName}' option '{optionName}': tracked DAPR file not found at canonical path '{fullCandidate}'.",
                fullCandidate);
        }

        // Resolve any symlink chain (on the file itself or its parent directories) and re-check tree confinement.
        string realTarget = ResolveRealFilePath(fullCandidate);
        if (!IsPathWithinRoot(canonicalRoot, realTarget))
        {
            throw new InvalidDataException(
                $"Resource '{resourceName}' option '{optionName}': canonical path '{fullCandidate}' links to '{realTarget}', which escapes approved DAPR components tree '{canonicalRoot}'.");
        }

        EnsureReadable(realTarget, resourceName, optionName);
        return realTarget;
    }

    private static void EnsureReadable(string path, string resourceName, string optionName)
    {
        try
        {
            using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            _ = stream.ReadByte();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new IOException(
                $"Resource '{resourceName}' option '{optionName}': DAPR file '{path}' is unreadable ({exception.GetType().Name}).",
                exception);
        }
    }

    private static string ResolveRealDirectoryPath(string directoryPath)
        => ResolveRealPath(directoryPath);

    private static string ResolveRealFilePath(string filePath)
        => ResolveRealPath(filePath);

    private static string ResolveRealPath(string path, int remainingHops = 40)
    {
        if (remainingHops <= 0)
        {
            throw new InvalidDataException($"Too many symbolic link hops while resolving '{path}'.");
        }

        string fullPath = Path.GetFullPath(path);
        string root = Path.GetPathRoot(fullPath) ?? string.Empty;
        string remainder = fullPath[root.Length..];
        string[] segments = remainder.Split(
            [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
            StringSplitOptions.RemoveEmptyEntries);

        string current = root;
        for (int i = 0; i < segments.Length; i++)
        {
            string next = Path.Combine(current, segments[i]);
            FileSystemInfo? target = TryResolveLinkTarget(next);
            if (target is not null)
            {
                string resolvedTarget = Path.IsPathRooted(target.FullName)
                    ? Path.GetFullPath(target.FullName)
                    : Path.GetFullPath(Path.Combine(current, target.FullName));
                if (i + 1 < segments.Length)
                {
                    string remainingSubPath = Path.Combine(segments[(i + 1)..]);
                    return ResolveRealPath(Path.Combine(resolvedTarget, remainingSubPath), remainingHops - 1);
                }

                return ResolveRealPath(resolvedTarget, remainingHops - 1);
            }

            current = next;
        }

        return Path.GetFullPath(current);
    }

    private static FileSystemInfo? TryResolveLinkTarget(string candidatePath)
    {
        if (Directory.Exists(candidatePath))
        {
            return Directory.ResolveLinkTarget(candidatePath, returnFinalTarget: false);
        }

        if (File.Exists(candidatePath))
        {
            return File.ResolveLinkTarget(candidatePath, returnFinalTarget: false);
        }

        return null;
    }

    private static bool IsPathWithinRoot(string rootPath, string candidatePath)
    {
        string relative = Path.GetRelativePath(rootPath, candidatePath);
        if (string.IsNullOrEmpty(relative) || string.Equals(relative, ".", StringComparison.Ordinal))
        {
            return false;
        }

        if (Path.IsPathRooted(relative))
        {
            return false;
        }

        return !string.Equals(relative, "..", StringComparison.Ordinal)
            && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            && !relative.StartsWith(".." + Path.AltDirectorySeparatorChar, StringComparison.Ordinal);
    }
}
