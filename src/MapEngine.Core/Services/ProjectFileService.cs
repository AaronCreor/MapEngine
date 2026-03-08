using System.Text.Json;
using System.Text.Json.Serialization;
using MapEngine.Core.Models;

namespace MapEngine.Core.Services;

public sealed class ProjectFileService
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() }
    };

    public void Save(MapProject project, string filePath)
    {
        ArgumentNullException.ThrowIfNull(project);

        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException("A project file path is required.", nameof(filePath));
        }

        var absoluteProjectPath = Path.GetFullPath(filePath);
        var projectDirectory = Path.GetDirectoryName(absoluteProjectPath) ?? AppContext.BaseDirectory;
        Directory.CreateDirectory(projectDirectory);

        var serializableProject = project.Clone();
        serializableProject.ProjectFilePath = absoluteProjectPath;
        serializableProject.BaseMapPath = MakeRelativeIfPossible(project.BaseMapPath, projectDirectory);
        serializableProject.ModifiedUtc = DateTimeOffset.UtcNow;

        var json = JsonSerializer.Serialize(serializableProject, SerializerOptions);
        File.WriteAllText(absoluteProjectPath, json);

        project.ProjectFilePath = absoluteProjectPath;
        project.ModifiedUtc = serializableProject.ModifiedUtc;
    }

    public MapProject Load(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException("A project file path is required.", nameof(filePath));
        }

        var absoluteProjectPath = Path.GetFullPath(filePath);
        var json = File.ReadAllText(absoluteProjectPath);
        var project = JsonSerializer.Deserialize<MapProject>(json, SerializerOptions)
            ?? throw new InvalidOperationException("The project file is empty or invalid.");

        project.ProjectFilePath = absoluteProjectPath;
        project.BaseMapPath = ResolvePath(project.BaseMapPath, Path.GetDirectoryName(absoluteProjectPath) ?? AppContext.BaseDirectory);

        return project;
    }

    private static string MakeRelativeIfPossible(string path, string baseDirectory)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return path;
        }

        var absolute = Path.GetFullPath(path);

        try
        {
            var relative = Path.GetRelativePath(baseDirectory, absolute);
            return string.IsNullOrWhiteSpace(relative) ? absolute : relative;
        }
        catch
        {
            return absolute;
        }
    }

    private static string ResolvePath(string path, string baseDirectory)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return path;
        }

        return Path.IsPathRooted(path)
            ? Path.GetFullPath(path)
            : Path.GetFullPath(Path.Combine(baseDirectory, path));
    }
}
