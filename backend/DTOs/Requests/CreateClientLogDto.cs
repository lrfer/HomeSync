namespace HomeSync.Api.DTOs.Requests;

/// <summary>
/// Dados para criação de um log do cliente.
/// </summary>
public class CreateClientLogDto
{
    /// <summary>
    /// Nível de gravidade do log (ex: Debug, Info, Warning, Error, Fatal).
    /// </summary>
    public string Level { get; set; } = "Error";

    /// <summary>
    /// Origem ou componente que gerou o log (ex: frontend, app).
    /// </summary>
    public string? Source { get; set; }

    /// <summary>
    /// Mensagem descritiva do log.
    /// </summary>
    public string Message { get; set; } = string.Empty;

    /// <summary>
    /// Rastreamento de pilha (Stack Trace) associado ao erro, se houver.
    /// </summary>
    public string? StackTrace { get; set; }

    /// <summary>
    /// O caminho da requisição HTTP que gerou o log/erro.
    /// </summary>
    public string? RequestPath { get; set; }

    /// <summary>
    /// O método HTTP (GET, POST, etc.) usado na requisição que gerou o erro.
    /// </summary>
    public string? RequestMethod { get; set; }

    /// <summary>
    /// E-mail do usuário autenticado no momento do log.
    /// </summary>
    public string? UserEmail { get; set; }

    /// <summary>
    /// Detalhes do dispositivo/navegador do cliente.
    /// </summary>
    public string? DeviceDetails { get; set; }
}

