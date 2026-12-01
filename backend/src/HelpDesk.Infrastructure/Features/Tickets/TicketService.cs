using HelpDesk.Application.Common.Interfaces;
using HelpDesk.Application.Common.Models;
using HelpDesk.Application.Features.Tickets;
using HelpDesk.Domain.Entities;
using HelpDesk.Domain.Enums;
using HelpDesk.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.Infrastructure.Features.Tickets;

public sealed class TicketService(
    IHelpDeskDbContext dbContext,
    HelpDeskDbContext sqlDbContext): ITicketService
{
    public async Task<ServiceResult<CreateTicketResponse>> CreateTicketAsync(
        CreateTicketRequest request,
        CurrentUserContext currentUser,
        CancellationToken cancellationToken = default)
    {
        // 1. Verify the authenticated user is an Employee.
        if (!string.Equals(
                currentUser.Role,
                nameof(UserRole.Employee),
                StringComparison.OrdinalIgnoreCase))
        {
            return ServiceResult<CreateTicketResponse>.Fail(
                "Only employees can create tickets.",
                ServiceErrorType.Forbidden);
        }

        // 2. Validate category and priority enum values.
        if (!Enum.IsDefined(request.Category))
        {
            return ServiceResult<CreateTicketResponse>.Fail(
                "Invalid ticket category.");
        }

        if (!Enum.IsDefined(request.Priority))
        {
            return ServiceResult<CreateTicketResponse>.Fail(
                "Invalid ticket priority.");
        }

        // 3. Normalize and validate text.
        var title = request.Title?.Trim();
        var description = request.Description?.Trim();

        if (string.IsNullOrWhiteSpace(title) || title.Length < 3)
        {
            return ServiceResult<CreateTicketResponse>.Fail(
                "Title must contain at least 3 characters.");
        }

        if (title.Length > 200)
        {
            return ServiceResult<CreateTicketResponse>.Fail(
                "Title cannot exceed 200 characters.");
        }

        if (string.IsNullOrWhiteSpace(description) || description.Length < 10)
        {
            return ServiceResult<CreateTicketResponse>.Fail(
                "Description must contain at least 10 characters.");
        }

        if (description.Length > 4000)
        {
            return ServiceResult<CreateTicketResponse>.Fail(
                "Description cannot exceed 4000 characters.");
        }

        // 4. Load the employee from the database.
        var employee = await dbContext.Users
            .Include(u => u.Department)
            .Include(u => u.Role)
            .FirstOrDefaultAsync(
                u => u.Id == currentUser.UserId,
                cancellationToken);

        if (employee is null || !employee.IsActive)
        {
            return ServiceResult<CreateTicketResponse>.Fail(
                "Authenticated employee was not found or is inactive.",
                ServiceErrorType.Forbidden);
        }

        // 5. Department is required for ticket ownership/scope.
        if (!employee.DepartmentId.HasValue || employee.Department is null)
        {
            return ServiceResult<CreateTicketResponse>.Fail(
                "Your account is not assigned to a department. Please contact the administrator.",
                ServiceErrorType.Validation);
        }

        if (!employee.Department.IsActive)
        {
            return ServiceResult<CreateTicketResponse>.Fail(
                "Your department is inactive. Please contact the administrator.",
                ServiceErrorType.Validation);
        }

        // 6. Generate a unique number from the existing SQL sequence.
        var sequenceValues = await sqlDbContext.Database
            .SqlQueryRaw<int>(
                "SELECT NEXT VALUE FOR dbo.TicketNumberSeq AS [Value]")
            .ToListAsync(cancellationToken);
        var sequenceNumber = sequenceValues.Single();

        var nowUtc = DateTime.UtcNow;
        var ticketNumber = $"TKT-{nowUtc.Year}-{sequenceNumber:D5}";

        // 7. Construct the Ticket entity.
        var ticket = new Ticket
        {
            TicketNumber = ticketNumber,
            Title = title,
            Description = description,
            Category = request.Category,
            Priority = request.Priority,

            Status = TicketStatus.Open,
            ReviewStatus = ReviewStatus.Pending,

            DepartmentId = employee.DepartmentId.Value,
            CreatedByUserId = employee.Id,

            AssignedToUserId = null,
            AssignedAtUtc = null,

            IsQueuedForAssignment = false,
            QueuedAtUtc = null,

            ReopenCount = 0,
            CreatedAtUtc = nowUtc
        };

        // 8. Add ticket.
        dbContext.Tickets.Add(ticket);

        // 9. Create audit record.
        var auditLog = new TicketAuditLog
        {
            Ticket = ticket,
            TicketNumber = ticketNumber,

            ActorUserId = employee.Id,
            ActorName = employee.FullName,
            ActorRole = employee.Role.Name,

            ActionType = AuditActionType.Created,
            FieldName = null,
            OldValue = null,
            NewValue = null,

            Notes = "Ticket created by employee.",
            IsRestricted = false,
            CreatedAtUtc = nowUtc
        };

        dbContext.TicketAuditLogs.Add(auditLog);

        // 10. Save ticket and audit record together.
        await dbContext.SaveChangesAsync(cancellationToken);

        // 11. Return response DTO.
        var response = new CreateTicketResponse(
            ticket.Id,
            ticket.TicketNumber,
            ticket.Title,
            ticket.Category.ToString(),
            ticket.Priority.ToString(),
            ticket.Status.ToString(),
            ticket.CreatedAtUtc);

        return ServiceResult<CreateTicketResponse>.Ok(
            response,
            "Ticket created successfully.");
    }
}