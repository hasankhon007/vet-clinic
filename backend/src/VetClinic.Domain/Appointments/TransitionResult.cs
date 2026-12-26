namespace VetClinic.Domain.Appointments;

/// <param name="Outcome">Whether the transition is allowed, or the first check that refused it.</param>
/// <param name="GuardFailures">Every failed data guard. Empty unless the outcome is <see cref="TransitionOutcome.GuardFailed"/>.</param>
public sealed record TransitionResult(TransitionOutcome Outcome, IReadOnlyList<GuardFailure> GuardFailures);
