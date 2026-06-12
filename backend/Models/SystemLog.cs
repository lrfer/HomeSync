using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace HomeSync.Api.Models;

/// <summary>
/// Representa um registro de log no sistema (banco de dados).
/// </summary>
public class SystemLog : IDocument
{
    /// <summary>
    /// ID exclusivo do log.
    /// </summary>
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }

    /// <summary>
    /// Versão do documento para concorrência (OCC).
    /// </summary>
    public int Version { get; set; }


    /// <summary>
    /// Nível de severidade do log (ex: Info, Warning, Error, Fatal).
    /// </summary>
    public string Level { get; set; } = "Error"; // "Info" | "Warning" | "Error" | "Fatal"

    /// <summary>
    /// Origem do log (ex: Backend, Frontend-Web, Frontend-Mobile).
    /// </summary>
    public string Source { get; set; } = "Backend"; // "Backend" | "Frontend-Web" | "Frontend-Mobile"

    /// <summary>
    /// Mensagem detalhada do log.
    /// </summary>
    public string Message { get; set; } = string.Empty;

    /// <summary>
    /// Rastreamento de pilha (Stack Trace) para exceções.
    /// </summary>
    public string? StackTrace { get; set; }

    /// <summary>
    /// O caminho da requisição HTTP que gerou o log.
    /// </summary>
    public string? RequestPath { get; set; }

    /// <summary>
    /// O método HTTP correspondente (GET, POST, etc.).
    /// </summary>
    public string? RequestMethod { get; set; }

    /// <summary>
    /// ID do usuário autenticado no momento da ação (opcional).
    /// </summary>
    public string? UserId { get; set; }

    /// <summary>
    /// E-mail do usuário no momento da ação (opcional).
    /// </summary>
    public string? UserEmail { get; set; }

    /// <summary>
    /// O cabeçalho User-Agent enviado pelo cliente (opcional).
    /// </summary>
    public string? UserAgent { get; set; }

    /// <summary>
    /// Detalhes adicionais do dispositivo (opcional).
    /// </summary>
    public string? DeviceDetails { get; set; }

    /// <summary>
    /// Data e hora de criação do registro de log.
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

