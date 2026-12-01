using System.ComponentModel.DataAnnotations;
using HelpDesk.Domain.Enums;

namespace HelpDesk.Application.Features.Tickets;

public sealed record CreateTicketRequest(
    [Required]
    [StringLength(200,MinimumLength=3)]
    string Title,
    
    [Required]
    [StringLength(4000, MinimumLength = 10)]
    string Description,

    TicketCategory Category,
    TicketPriority Priority
);