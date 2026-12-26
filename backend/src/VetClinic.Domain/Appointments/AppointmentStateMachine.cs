using VetClinic.Domain.Users;

namespace VetClinic.Domain.Appointments;

/// <summary>
/// Every transition rule of TASK.md section 5. No other code decides whether a transition is allowed (BR-1).
/// </summary>
public static class AppointmentStateMachine
{
    private enum PermittedActor
    {
        Administrator,
        AssignedVeterinarian,
    }

    private static readonly Edge[] Edges =
    [
        // T1 to T9
        new(AppointmentStatus.Scheduled, AppointmentStatus.CheckedIn, PermittedActor.Administrator),
        new(AppointmentStatus.CheckedIn, AppointmentStatus.InProgress, PermittedActor.AssignedVeterinarian),
        new(AppointmentStatus.InProgress, AppointmentStatus.Ready, PermittedActor.AssignedVeterinarian, Guard: CheckReady),
        new(AppointmentStatus.Ready, AppointmentStatus.Paid, PermittedActor.Administrator, Guard: CheckPaid),
        new(AppointmentStatus.Paid, AppointmentStatus.Closed, PermittedActor.Administrator),
        new(AppointmentStatus.InProgress, AppointmentStatus.OnHold, PermittedActor.AssignedVeterinarian, RequiresReason: true),
        new(AppointmentStatus.OnHold, AppointmentStatus.InProgress, PermittedActor.AssignedVeterinarian),
        new(AppointmentStatus.Scheduled, AppointmentStatus.Cancelled, PermittedActor.Administrator, RequiresReason: true),
        new(AppointmentStatus.CheckedIn, AppointmentStatus.Cancelled, PermittedActor.Administrator, RequiresReason: true),

        // R1 to R4
        new(AppointmentStatus.CheckedIn, AppointmentStatus.Scheduled, PermittedActor.Administrator, RequiresReason: true),
        new(AppointmentStatus.InProgress, AppointmentStatus.CheckedIn, PermittedActor.Administrator, RequiresReason: true, Guard: CheckNothingRecorded),
        new(AppointmentStatus.Ready, AppointmentStatus.InProgress, PermittedActor.Administrator, RequiresReason: true),
        new(AppointmentStatus.Paid, AppointmentStatus.Ready, PermittedActor.Administrator, RequiresReason: true),
    ];

    /// <summary>The statuses without a way out. An appointment in any other status is still open.</summary>
    public static IReadOnlyList<AppointmentStatus> TerminalStatuses { get; } =
        [.. Enum.GetValues<AppointmentStatus>().Where(status => Edges.All(edge => edge.From != status))];

    /// <summary>
    /// Decides about one transition. The checks run in this order: listed, permitted actor, reason, data guards.
    /// A blank reason or diagnosis counts as missing.
    /// </summary>
    public static TransitionResult Check(
        AppointmentStatus from,
        AppointmentStatus to,
        TransitionActor actor,
        Guid assignedVeterinarianId,
        string? reason,
        TransitionFacts facts)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(facts);

        var edge = Edges.SingleOrDefault(edge => edge.From == from && edge.To == to);
        if (edge is null)
        {
            return new TransitionResult(TransitionOutcome.NotListed, []);
        }

        if (!IsPermitted(edge, actor, assignedVeterinarianId))
        {
            return new TransitionResult(TransitionOutcome.Forbidden, []);
        }

        if (edge.RequiresReason && string.IsNullOrWhiteSpace(reason))
        {
            return new TransitionResult(TransitionOutcome.ReasonRequired, []);
        }

        GuardFailure[] failures = edge.Guard is null ? [] : [.. edge.Guard(facts)];
        return new TransitionResult(
            failures.Length == 0 ? TransitionOutcome.Allowed : TransitionOutcome.GuardFailed,
            failures);
    }

    /// <summary>
    /// The transitions this user may ask for. Data guards are not applied, so that a user can try the transition
    /// and learn what is still missing.
    /// </summary>
    public static IReadOnlyList<AvailableTransition> GetAvailable(
        AppointmentStatus from,
        TransitionActor actor,
        Guid assignedVeterinarianId)
    {
        ArgumentNullException.ThrowIfNull(actor);

        return
        [
            .. Edges
                .Where(edge => edge.From == from && IsPermitted(edge, actor, assignedVeterinarianId))
                .Select(edge => new AvailableTransition(edge.To, edge.RequiresReason)),
        ];
    }

    private static bool IsPermitted(Edge edge, TransitionActor actor, Guid assignedVeterinarianId) =>
        edge.PermittedActor switch
        {
            PermittedActor.Administrator => actor.Role == Role.Administrator,
            PermittedActor.AssignedVeterinarian =>
                actor.Role == Role.Veterinarian && actor.EmployeeId == assignedVeterinarianId,
            _ => false,
        };

    private static IEnumerable<GuardFailure> CheckReady(TransitionFacts facts)
    {
        if (string.IsNullOrWhiteSpace(facts.Diagnosis))
        {
            yield return GuardFailure.DiagnosisMissing;
        }

        if (facts.LineItemCount == 0)
        {
            yield return GuardFailure.LineItemsMissing;
        }
    }

    private static IEnumerable<GuardFailure> CheckPaid(TransitionFacts facts)
    {
        if (facts.Balance != 0)
        {
            yield return GuardFailure.BalanceNotZero;
        }
    }

    private static IEnumerable<GuardFailure> CheckNothingRecorded(TransitionFacts facts)
    {
        if (facts.LineItemCount > 0)
        {
            yield return GuardFailure.LineItemsExist;
        }

        if (facts.PrescriptionCount > 0)
        {
            yield return GuardFailure.PrescriptionsExist;
        }
    }

    private sealed record Edge(
        AppointmentStatus From,
        AppointmentStatus To,
        PermittedActor PermittedActor,
        bool RequiresReason = false,
        Func<TransitionFacts, IEnumerable<GuardFailure>>? Guard = null);
}
