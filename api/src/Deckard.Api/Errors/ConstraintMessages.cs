using Deckard.Infrastructure.Data;

namespace Deckard.Api.Errors;

/// <summary>
/// pt-BR messages for database index/constraint violations, keyed by the names in the migration scripts (0001–0003).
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
        ["ux_license_grant_open_person"] = "Esta licença já está concedida a esta pessoa.",
        ["ux_license_grant_open_asset"] = "Esta licença já está concedida a este ativo.",
        ["ux_license_sku_part_number"] = "Já existe uma licença para este plano do Microsoft 365.",
        ["ck_license_name"] = "O nome deve ter entre 1 e 200 caracteres.",
        ["ck_license_kind_fields"] = "Pacote não tem pacote, métrica nem quantidade; licença precisa de métrica.",
        ["ck_license_parent_not_self"] = "Uma licença não pode pertencer a si mesma.",
        ["ck_license_included_needs_parent"] = "Licença incluída em pacote precisa do pacote informado.",
        ["ck_license_oem_metric"] = "Licença OEM deve ser por dispositivo ou por core.",
        ["ck_license_quantity"] = "A quantidade não pode ser negativa.",
        ["ck_license_dates"] = "O fim da vigência não pode ser anterior ao início.",
        ["ck_license_cost"] = "O custo não pode ser negativo e precisa da periodicidade.",
        ["ck_license_grant_one_target"] = "Informe exatamente um alvo: uma pessoa ou um ativo.",
        ["ck_license_grant_end"] = "Encerramento de concessão incompleto.",
        ["ck_license_grant_dates"] = "A data de fim não pode ser anterior à data de início.",
        ["ck_license_grant_units"] = "A quantidade de cores deve ser maior que zero.",
        ["ck_license_grant_correction_note"] = "A correção exige uma observação.",
        ["fk_license_parent"] = "O pacote informado não existe.",
        ["fk_license_holder"] = "O titular informado não existe.",
        ["fk_license_grant_license"] = "A licença informada não existe.",
        ["fk_license_grant_person"] = "A pessoa informada não existe.",
        ["fk_license_grant_asset"] = "O ativo informado não existe.",
        ["ux_access_system_name_key"] = "Já existe um sistema com este nome.",
        ["ck_access_system_name"] = "O nome deve ter entre 1 e 200 caracteres.",
        ["ux_access_grant_open"] = "Esta pessoa já tem acesso aberto a este sistema.",
        ["ck_access_grant_account"] = "A conta deve ter entre 1 e 200 caracteres.",
        ["ck_access_grant_end"] = "Encerramento de acesso incompleto.",
        ["ck_access_grant_dates"] = "A data de fim não pode ser anterior à data de início.",
        ["ck_access_grant_end_reason"] = "Motivo de encerramento inválido.",
        ["ck_access_grant_correction_note"] = "A correção exige uma observação.",
        ["fk_access_grant_system"] = "O sistema informado não existe.",
        ["fk_access_grant_person"] = "A pessoa informada não existe.",
        ["ux_offboarding_open"] = "Esta pessoa já tem um desligamento aberto.",
        ["ux_offboarding_offboarded"] = "Esta pessoa já está desligada. Reative-a antes.",
        ["ck_offboarding_task_justification"] = "Informe a justificativa para \"não se aplica\".",
        ["ux_offboarding_task_asset_assignment"] = "Este item já tem tarefa no checklist.",
        ["ux_offboarding_task_license_grant"] = "Este item já tem tarefa no checklist.",
        ["ux_offboarding_task_access_grant"] = "Este item já tem tarefa no checklist.",
        ["ux_offboarding_task_license"] = "Este item já tem tarefa no checklist.",
    };

    public static string For(string message)
    {
        var name = SqlErrors.TryGetConstraintName(message);
        return name is not null && Messages.TryGetValue(name, out var text) ? text : Generic;
    }
}
