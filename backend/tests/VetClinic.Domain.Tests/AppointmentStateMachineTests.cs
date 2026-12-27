using VetClinic.Domain.Appointments;
using VetClinic.Domain.Users;
using static VetClinic.Domain.Appointments.AppointmentStatus;

namespace VetClinic.Domain.Tests;

// BR-1 and AC-4: the transition table of TASK.md section 5.
public class AppointmentStateMachineTests
{
    private const string Reason = "Entered by mistake";

    private static readonly Guid AssignedVeterinarianId = Guid.NewGuid();

    private static readonly TransitionActor Administrator = new(Role.Administrator, Guid.NewGuid());
    private static readonly TransitionActor AssignedVeterinarian = new(Role.Veterinarian, AssignedVeterinarianId);
    private static readonly TransitionActor OtherVeterinarian = new(Role.Veterinarian, Guid.NewGuid());
    private static readonly TransitionActor PetOwner = new(Role.PetOwner, null);

    private static readonly TransitionActor[] Actors =
        [Administrator, AssignedVeterinarian, OtherVeterinarian, PetOwner];

    // Nothing is recorded yet, and the balance differs from zero. Meets the guard of R2 only.
    private static readonly TransitionFacts NothingRecorded = new(null, 0, 0, 10m);

    // Meets the guards of T3 and T4, but not the one of R2.
    private static readonly TransitionFacts TreatedAndPaid = new("Otitis", 1, 1, 0m);

    // Written out from TASK.md, so that a mistake in the table of the code is found.
    private static readonly Dictionary<string, ListedEdge> ListedEdges = new()
    {
        ["T1"] = new(Scheduled, CheckedIn, Administrator, NeedsReason: false, NothingRecorded),
        ["T2"] = new(CheckedIn, InProgress, AssignedVeterinarian, NeedsReason: false, NothingRecorded),
        ["T3"] = new(InProgress, Ready, AssignedVeterinarian, NeedsReason: false, new("Otitis", 1, 0, 10m)),
        ["T4"] = new(Ready, Paid, Administrator, NeedsReason: false, new(null, 0, 0, 0m)),
        ["T5"] = new(Paid, Closed, Administrator, NeedsReason: false, NothingRecorded),
        ["T6"] = new(InProgress, OnHold, AssignedVeterinarian, NeedsReason: true, NothingRecorded),
        ["T7"] = new(OnHold, InProgress, AssignedVeterinarian, NeedsReason: false, NothingRecorded),
        ["T8"] = new(Scheduled, Cancelled, Administrator, NeedsReason: true, NothingRecorded),
        ["T9"] = new(CheckedIn, Cancelled, Administrator, NeedsReason: true, NothingRecorded),
        ["R1"] = new(CheckedIn, Scheduled, Administrator, NeedsReason: true, NothingRecorded),
        ["R2"] = new(InProgress, CheckedIn, Administrator, NeedsReason: true, NothingRecorded),
        ["R3"] = new(Ready, InProgress, Administrator, NeedsReason: true, NothingRecorded),
        ["R4"] = new(Paid, Ready, Administrator, NeedsReason: true, NothingRecorded),
    };

    public static TheoryData<string> EdgeNames => new(ListedEdges.Keys);

    public static TheoryData<string> EdgeNamesWithReason =>
        new(ListedEdges.Where(edge => edge.Value.NeedsReason).Select(edge => edge.Key));

    public static TheoryData<string> EdgeNamesWithoutDataGuard =>
        new(ListedEdges.Keys.Where(name => name is not ("T3" or "T4" or "R2")));

    public static TheoryData<AppointmentStatus, AppointmentStatus> AllPairs
    {
        get
        {
            var pairs = new TheoryData<AppointmentStatus, AppointmentStatus>();
            foreach (var from in Enum.GetValues<AppointmentStatus>())
            {
                foreach (var to in Enum.GetValues<AppointmentStatus>())
                {
                    pairs.Add(from, to);
                }
            }

            return pairs;
        }
    }

    [Fact]
    public void Only_Closed_and_Cancelled_are_terminal() =>
        Assert.Equal([Closed, Cancelled], AppointmentStateMachine.TerminalStatuses);

    [Theory]
    [MemberData(nameof(EdgeNames))]
    public void Listed_edge_is_allowed_for_its_actor_when_its_guards_are_met(string name)
    {
        var edge = ListedEdges[name];

        var result = Check(edge, edge.Actor, edge.NeedsReason ? Reason : null, edge.Facts);

        Assert.Equal(TransitionOutcome.Allowed, result.Outcome);
        Assert.Empty(result.GuardFailures);
    }

    [Theory]
    [MemberData(nameof(EdgeNamesWithoutDataGuard))]
    public void Edge_without_a_data_guard_is_allowed_whatever_is_recorded(string name)
    {
        var edge = ListedEdges[name];

        Assert.All(new[] { NothingRecorded, TreatedAndPaid }, facts =>
            Assert.Equal(TransitionOutcome.Allowed, Check(edge, edge.Actor, Reason, facts).Outcome));
    }

    [Theory]
    [MemberData(nameof(AllPairs))]
    public void Only_the_listed_pairs_are_accepted(AppointmentStatus from, AppointmentStatus to)
    {
        var edge = ListedEdges.Values.SingleOrDefault(edge => edge.From == from && edge.To == to);

        if (edge is not null)
        {
            Assert.Equal(TransitionOutcome.Allowed, Check(edge, edge.Actor, Reason, edge.Facts).Outcome);
            return;
        }

        // No user, reason or data makes an unlisted transition possible.
        foreach (var actor in Actors)
        {
            foreach (var facts in new[] { NothingRecorded, TreatedAndPaid })
            {
                foreach (var reason in new[] { null, Reason })
                {
                    var result = AppointmentStateMachine.Check(from, to, actor, AssignedVeterinarianId, reason, facts);

                    Assert.Equal(TransitionOutcome.NotListed, result.Outcome);
                    Assert.Empty(result.GuardFailures);
                }
            }
        }
    }

    [Fact]
    public void All_pairs_are_the_64_pairs_of_eight_statuses_and_13_of_them_are_listed()
    {
        Assert.Equal(64, AllPairs.Count);
        Assert.Equal(13, ListedEdges.Values.Select(edge => (edge.From, edge.To)).Distinct().Count());
    }

    // Also when the reason and the data are missing, because the actor is checked first.
    [Theory]
    [MemberData(nameof(EdgeNames))]
    public void Edge_is_forbidden_for_every_other_actor(string name)
    {
        var edge = ListedEdges[name];
        var others = Actors.Where(actor => actor != edge.Actor).ToList();

        Assert.Equal(3, others.Count);
        Assert.All(others, actor =>
        {
            Assert.Equal(TransitionOutcome.Forbidden, Check(edge, actor, Reason, edge.Facts).Outcome);
            Assert.Equal(TransitionOutcome.Forbidden, Check(edge, actor, null, NothingRecorded).Outcome);
        });
    }

    [Theory]
    [InlineData(Role.Administrator)]
    [InlineData(Role.PetOwner)]
    public void Employee_id_of_the_assigned_veterinarian_is_not_enough_without_the_role(Role role)
    {
        var result = Check(ListedEdges["T2"], new TransitionActor(role, AssignedVeterinarianId), null, NothingRecorded);

        Assert.Equal(TransitionOutcome.Forbidden, result.Outcome);
    }

    [Theory]
    [MemberData(nameof(EdgeNamesWithReason))]
    public void Missing_or_blank_reason_is_refused(string name)
    {
        var edge = ListedEdges[name];

        Assert.All(new[] { null, "", " \t\n" }, reason =>
            Assert.Equal(TransitionOutcome.ReasonRequired, Check(edge, edge.Actor, reason, edge.Facts).Outcome));
    }

    [Fact]
    public void Missing_reason_is_reported_before_a_failed_data_guard()
    {
        var result = Check(ListedEdges["R2"], Administrator, null, TreatedAndPaid);

        Assert.Equal(TransitionOutcome.ReasonRequired, result.Outcome);
        Assert.Empty(result.GuardFailures);
    }

    [Theory]
    [InlineData(null, 1, new[] { GuardFailure.DiagnosisMissing })]
    [InlineData("", 1, new[] { GuardFailure.DiagnosisMissing })]
    [InlineData(" \t\n", 1, new[] { GuardFailure.DiagnosisMissing })]
    [InlineData("Otitis", 0, new[] { GuardFailure.LineItemsMissing })]
    [InlineData(null, 0, new[] { GuardFailure.DiagnosisMissing, GuardFailure.LineItemsMissing })]
    public void T3_without_a_diagnosis_or_a_line_item_fails_its_guard(
        string? diagnosis, int lineItemCount, GuardFailure[] expected)
    {
        var facts = new TransitionFacts(diagnosis, lineItemCount, 0, 0m);

        AssertGuardFailed(expected, Check(ListedEdges["T3"], AssignedVeterinarian, null, facts));
    }

    [Theory]
    [InlineData(0.01)]
    [InlineData(-0.01)]
    public void T4_with_a_balance_other_than_zero_fails_its_guard(double balance)
    {
        var facts = TreatedAndPaid with { Balance = (decimal)balance };

        AssertGuardFailed([GuardFailure.BalanceNotZero], Check(ListedEdges["T4"], Administrator, null, facts));
    }

    [Theory]
    [InlineData(1, 0, new[] { GuardFailure.LineItemsExist })]
    [InlineData(0, 1, new[] { GuardFailure.PrescriptionsExist })]
    [InlineData(1, 1, new[] { GuardFailure.LineItemsExist, GuardFailure.PrescriptionsExist })]
    public void R2_with_a_line_item_or_a_prescription_fails_its_guard(
        int lineItemCount, int prescriptionCount, GuardFailure[] expected)
    {
        var facts = new TransitionFacts(null, lineItemCount, prescriptionCount, 0m);

        AssertGuardFailed(expected, Check(ListedEdges["R2"], Administrator, Reason, facts));
    }

    [Fact]
    public void Available_transitions_are_the_listed_edges_of_the_actor_with_their_need_for_a_reason()
    {
        foreach (var from in Enum.GetValues<AppointmentStatus>())
        {
            foreach (var actor in Actors)
            {
                var expected = ListedEdges.Values
                    .Where(edge => edge.From == from && edge.Actor == actor)
                    .Select(edge => new AvailableTransition(edge.To, edge.NeedsReason));

                var available = AppointmentStateMachine.GetAvailable(from, actor, AssignedVeterinarianId);

                Assert.Equal(expected.OrderBy(transition => transition.To), available.OrderBy(transition => transition.To));
            }
        }
    }

    private static TransitionResult Check(ListedEdge edge, TransitionActor actor, string? reason, TransitionFacts facts) =>
        AppointmentStateMachine.Check(edge.From, edge.To, actor, AssignedVeterinarianId, reason, facts);

    private static void AssertGuardFailed(GuardFailure[] expected, TransitionResult result)
    {
        Assert.Equal(TransitionOutcome.GuardFailed, result.Outcome);
        Assert.Equal(expected, result.GuardFailures);
    }

    private sealed record ListedEdge(
        AppointmentStatus From,
        AppointmentStatus To,
        TransitionActor Actor,
        bool NeedsReason,
        TransitionFacts Facts);
}
