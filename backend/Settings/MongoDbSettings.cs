namespace HomeSync.Api.Settings;

/// <summary>
/// Configurações de conexão com o MongoDB, lidas do appsettings.json.
/// </summary>
public class MongoDbSettings
{
    public string ConnectionString { get; set; } = string.Empty;
    public string DatabaseName { get; set; } = string.Empty;
}
