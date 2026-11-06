namespace Deckard.Core.Assets;

/// <summary>
/// Outcome of an asset operation. When allowed: the new status, the reason the open assignment is
/// closed (null keeps it), and whether a new assignment is opened.
/// </summary>
public sealed record AssetDecision(
    bool Allowed,
    string? Refusal,
    AssetStatus NewStatus,
    AssignmentEndReason? CloseReason,
    bool OpensAssignment)
{
    public static AssetDecision Refuse(string message) => new(false, message, default, null, false);

    public static AssetDecision Allow(AssetStatus newStatus, AssignmentEndReason? closeReason = null, bool opens = false) =>
        new(true, null, newStatus, closeReason, opens);
}

/// <summary>
/// The asset lifecycle (data-model "Ciclo de vida do ativo"). "Holder" is the person of the open assignment.
/// </summary>
public static class AssetRules
{
    public const string RetiredOrLost = "Ativo desativado ou perdido não pode ser entregue.";
    public const string AlreadyHeld = "Este ativo já está com uma pessoa. Use a transferência.";
    public const string InactivePerson = "Pessoa desativada não pode receber ativos.";
    public const string NoHolder = "Este ativo não está com ninguém.";
    public const string SameHolder = "O ativo já está com esta pessoa.";
    public const string SameStatus = "O ativo já está neste estado.";
    public const string InUseNeedsHolder = "Para colocar o ativo em uso, entregue-o a uma pessoa.";
    public const string InStockWithHolder = "O ativo está com uma pessoa. Registre a devolução.";
    public const string RepairOnlyFromStockOrUse = "Só ativos em reserva ou em uso podem ir para reparo.";
    public const string InStockOnlyFromRepairRetiredLost = "Só ativos em reparo, desativados ou perdidos voltam para a reserva por mudança de estado.";
    public const string InvalidReturnStatus = "Na devolução, o estado deve ser em reserva, em reparo, desativado ou perdido.";
    public const string NotAssignable = "Só ativos em reserva ou em reparo podem ser entregues.";
    public const string OffboardedPerson = "Pessoa desligada não pode receber ativos. Reative-a antes.";

    public static AssetDecision Assign(AssetStatus status, long? holderId, bool personIsActive, bool personIsOffboarded = false)
    {
        if (status is AssetStatus.Retired or AssetStatus.Lost) return AssetDecision.Refuse(RetiredOrLost);
        if (holderId is not null) return AssetDecision.Refuse(AlreadyHeld);
        if (status is not (AssetStatus.InStock or AssetStatus.InRepair)) return AssetDecision.Refuse(NotAssignable);
        if (!personIsActive) return AssetDecision.Refuse(InactivePerson);
        if (personIsOffboarded) return AssetDecision.Refuse(OffboardedPerson);
        return AssetDecision.Allow(AssetStatus.InUse, opens: true);
    }

    /// <summary>A transfer keeps the status: an asset in repair stays in repair with the new holder.</summary>
    public static AssetDecision Transfer(AssetStatus status, long? holderId, long targetPersonId, bool personIsActive, bool personIsOffboarded = false)
    {
        if (holderId is null) return AssetDecision.Refuse(NoHolder);
        if (holderId == targetPersonId) return AssetDecision.Refuse(SameHolder);
        if (!personIsActive) return AssetDecision.Refuse(InactivePerson);
        if (personIsOffboarded) return AssetDecision.Refuse(OffboardedPerson);
        return AssetDecision.Allow(status, AssignmentEndReason.Transfer, opens: true);
    }

    public static AssetDecision Return(long? holderId, AssetStatus target)
    {
        if (holderId is null) return AssetDecision.Refuse(NoHolder);
        if (target == AssetStatus.InUse) return AssetDecision.Refuse(InvalidReturnStatus);
        return AssetDecision.Allow(target, AssignmentEndReason.Return);
    }

    public static AssetDecision ChangeStatus(AssetStatus status, long? holderId, AssetStatus target)
    {
        if (status == target) return AssetDecision.Refuse(SameStatus);

        return target switch
        {
            AssetStatus.InRepair when status is AssetStatus.InStock or AssetStatus.InUse => AssetDecision.Allow(AssetStatus.InRepair),
            AssetStatus.InRepair => AssetDecision.Refuse(RepairOnlyFromStockOrUse),

            AssetStatus.InUse when status == AssetStatus.InRepair && holderId is not null => AssetDecision.Allow(AssetStatus.InUse),
            AssetStatus.InUse => AssetDecision.Refuse(InUseNeedsHolder),

            AssetStatus.InStock when holderId is not null => AssetDecision.Refuse(InStockWithHolder),
            AssetStatus.InStock when status is AssetStatus.InRepair or AssetStatus.Retired or AssetStatus.Lost => AssetDecision.Allow(AssetStatus.InStock),
            AssetStatus.InStock => AssetDecision.Refuse(InStockOnlyFromRepairRetiredLost),

            AssetStatus.Retired => AssetDecision.Allow(AssetStatus.Retired, holderId is null ? null : AssignmentEndReason.Retirement),
            AssetStatus.Lost => AssetDecision.Allow(AssetStatus.Lost, holderId is null ? null : AssignmentEndReason.Loss),

            _ => AssetDecision.Refuse(SameStatus),
        };
    }

    /// <summary>A correction closes the open assignment as an empty period and puts the asset back in stock.</summary>
    public static AssetDecision Correct(long? holderId) =>
        holderId is null ? AssetDecision.Refuse(NoHolder) : AssetDecision.Allow(AssetStatus.InStock, AssignmentEndReason.Correction);
}
