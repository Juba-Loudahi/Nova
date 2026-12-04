namespace Nova.DI.Dashboard.Services;

public sealed class RepositoryLocator
{
    public RepositoryLocator(IWebHostEnvironment environment)
        : this(environment.ContentRootPath)
    {
    }

    public RepositoryLocator(string start)
    {
        var directory = new DirectoryInfo(start);
        while (directory is not null && !directory.GetFiles("Nova.DI.slnx").Any() && !directory.GetFiles("Nova.DI.sln").Any())
        {
            directory = directory.Parent;
        }

        Root = directory?.FullName ?? start;
        ArtifactsDirectory = Path.Combine(Root, "artifacts", "dashboard");
    }

    public string Root { get; }

    public string ArtifactsDirectory { get; }

    public string LatestReportPath => Path.Combine(ArtifactsDirectory, "latest.json");
}
