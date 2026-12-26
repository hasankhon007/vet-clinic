namespace VetClinic.Domain.Appointments;

/// <summary>Why the data of an appointment does not allow a transition.</summary>
public enum GuardFailure
{
    /// <summary>T3: the diagnosis is not filled in.</summary>
    DiagnosisMissing,

    /// <summary>T3: there is no line item.</summary>
    LineItemsMissing,

    /// <summary>T4: the balance is not zero.</summary>
    BalanceNotZero,

    /// <summary>R2: there are line items.</summary>
    LineItemsExist,

    /// <summary>R2: there are prescriptions.</summary>
    PrescriptionsExist,
}
