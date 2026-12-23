using DevExpress.DataAccess.Sql;
using DevExpress.DataAccess.Web;
using DevExpress.DataAccess.Wizard.Services;
using XafAIReportDesigner.Module.Services;

namespace XafAIReportDesigner.Web.Services;

/// <summary>
/// Resolves the app's name-only connection (layouts never carry credentials) to real
/// PostgreSQL parameters for preview/export — the web equivalent of the WinForms
/// AppConnectionStorageService (DX: IConnectionProviderFactory in DI).
/// </summary>
public sealed class AppConnectionProvider(string connectionString) : IConnectionProviderService
{
    public const string AppConnectionName = SchemaSqlDataSourceFactory.AppConnectionName;

    public SqlDataConnection LoadConnection(string connectionName)
    {
        if (connectionName != AppConnectionName)
            throw new KeyNotFoundException($"Connection '{connectionName}' not found.");
        return new SqlDataConnection(connectionName,
            SchemaSqlDataSourceFactory.BuildConnectionParameters(connectionString));
    }
}

public sealed class AppConnectionProviderFactory(IConnectionProviderService service) : IConnectionProviderFactory
{
    public IConnectionProviderService Create() => service;
}
