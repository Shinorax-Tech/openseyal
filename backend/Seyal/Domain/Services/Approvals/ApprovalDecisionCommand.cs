using Seyal.Features.Approvals;

namespace Seyal.Domain.Services.Approvals;

public sealed record ApprovalDecisionCommand(Guid ApprovalId,
                                             string IfMatch,
                                             ApprovalDecision Decision,
                                             string? Reason,
                                             ApprovalDecisionTerms? Terms,
                                             bool Override);