using System.ComponentModel.DataAnnotations;

namespace HomeSync.Api.DTOs.Requests;

public class CreateCommentRequestDto
{
    [Required]
    public string Body { get; set; } = string.Empty;
}
