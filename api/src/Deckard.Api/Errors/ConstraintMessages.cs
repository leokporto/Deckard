using Deckard.Infrastructure.Data;

namespace Deckard.Api.Errors;

/// <summary>
/// pt-BR messages for database index/constraint violations, keyed by the names in 0001_initial_schema.sql.
/// </summary>
public static class ConstraintMessages
{
    public const string Generic = "A operação viola uma regra de integridade dos dados.";

    private static readonly Dictionary<string, string> Messages = new()
    {
        ["ux_person_entra_object_id"] = "Já existe uma pessoa vinculada a esta conta do Entra ID.",
        ["ux_person_email"] = "Já existe uma pessoa com este e-mail.",
        ["ux_asset_tag"] = "Já existe um ativo com esta etiqueta patrimonial.",
        ["ux_asset_serial_number"] = "Já existe um ativo com este número de série.",
        ["ux_asset_assignment_open"] = "Este ativo já está com outra pessoa.",
        ["ck_person_source"] = "Origem de pessoa inválida.",
        ["ck_person_source_entra"] = "Pessoa do Entra ID precisa do identificador da conta e da situação.",
        ["ck_person_source_manual"] = "Pessoa manual não pode ter identificador nem situação do Entra ID.",
        ["ck_person_display_name"] = "O nome deve ter entre 1 e 200 caracteres.",
        ["ck_asset_asset_tag"] = "A etiqueta patrimonial deve ter entre 1 e 50 caracteres.",
        ["ck_asset_type"] = "Tipo de ativo inválido.",
        ["ck_asset_status"] = "Estado de ativo inválido.",
        ["ck_asset_environment"] = "Ambiente inválido.",
        ["ck_asset_server_fields"] = "Ambiente e quantidade de cores só se aplicam a servidores.",
        ["ck_asset_host_only_vm"] = "Só servidores virtuais podem ter hospedeiro.",
        ["ck_asset_host_not_self"] = "Um ativo não pode hospedar a si mesmo.",
        ["ck_asset_warranty"] = "O fim da garantia não pode ser anterior à data de compra.",
        ["ck_asset_cpu_cores"] = "A quantidade de cores deve ser maior que zero.",
        ["ck_asset_assignment_end"] = "Encerramento de vínculo incompleto.",
        ["ck_asset_assignment_dates"] = "A data de fim não pode ser anterior à data de início.",
        ["ck_asset_assignment_end_reason"] = "Motivo de encerramento inválido.",
        ["ck_asset_assignment_correction_note"] = "A correção exige uma observação.",
        ["ck_asset_status_change_differs"] = "O ativo já está neste estado.",
        ["fk_asset_host"] = "O hospedeiro informado não existe.",
        ["fk_asset_assignment_asset"] = "O ativo informado não existe.",
        ["fk_asset_assignment_person"] = "A pessoa informada não existe.",
    };

    public static string For(string message)
    {
        var name = SqlErrors.TryGetConstraintName(message);
        return name is not null && Messages.TryGetValue(name, out var text) ? text : Generic;
    }
}
