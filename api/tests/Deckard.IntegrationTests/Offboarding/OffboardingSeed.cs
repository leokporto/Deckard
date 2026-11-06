using System.Net;
using Deckard.Api.Contracts;
using Deckard.Core.Offboarding;
using Deckard.IntegrationTests.Infrastructure;
using Deckard.IntegrationTests.Licenses;
using Shouldly;

namespace Deckard.IntegrationTests.Offboarding;

/// <summary>
/// The person of the independent test of US2: a notebook in use, a per-seat license, a package license,
/// an ERP access and a license she holds (granted to a server).
/// </summary>
public sealed record TypicalPerson(
    long PersonId, long NotebookId, long SeatLicenseId, long SeatGrantId, long PackageLicenseId, long PackageGrantId,
    long ErpId, long ErpAccessId, long HeldLicenseId)
{
    public static readonly DateOnly NextBilling = new(2026, 4, 5);
    public static readonly DateOnly Start = new(2026, 1, 15);

    public static async Task<TypicalPerson> SeedAsync(TestData data, string name = "João")
    {
        var person = await data.ManualPersonAsync(name);
        var notebook = await data.AssetAsync($"NB-{name}", status: "in_use");
        await data.OpenAssignmentAsync(notebook, person, Start);

        var seat = await data.LicenseAsync($"Claude Team {name}", quantity: 5, billing: "per_seat", nextBillingDate: NextBilling);
        var seatGrant = await data.GrantAsync(seat, personId: person, start: Start);

        var package = await data.PackageAsync($"Parceiro {name}");
        var packaged = await data.LicenseAsync($"Visual Studio Pro {name}", quantity: 3, billing: "included_in_package", parentId: package);
        var packageGrant = await data.GrantAsync(packaged, personId: person, start: Start);

        var erp = await data.AccessSystemAsync($"ERP {name}");
        var access = await data.AccessGrantAsync(erp, person, "joao.silva", Start);

        var server = await data.ServerAsync($"SRV-{name}", cpuCores: 8);
        var held = await data.LicenseAsync($"VS Enterprise {name}", metric: "shared", quantity: null, holderPersonId: person);
        await data.GrantAsync(held, assetId: server, start: Start);

        return new TypicalPerson(person, notebook, seat, seatGrant, packaged, packageGrant, erp, access, held);
    }
}

public static class OffboardingRequests
{
    public static Task<HttpResponseMessage> OpenAsync(this HttpClient client, long personId) =>
        client.PostAsync($"/api/persons/{personId}/offboardings", null, TestContext.Current.CancellationToken);

    public static Task<OffboardingDetail> OpenOkAsync(this HttpClient client, long personId) =>
        client.OpenAsync(personId).ShouldBeAsync<OffboardingDetail>(HttpStatusCode.Created);

    public static Task<OffboardingDetail> OffboardingAsync(this HttpClient client, long id) =>
        client.Get($"/api/offboardings/{id}").ShouldBeAsync<OffboardingDetail>(HttpStatusCode.OK);

    public static Task<HttpResponseMessage> ResolveAsync(this HttpClient client, long taskId, OffboardingTaskStatus? status, string? justification = null) =>
        client.PostJsonAsync($"/api/offboarding-tasks/{taskId}/resolve", new ResolveTaskRequest(status, justification));

    public static Task<OffboardingTaskResponse> ResolveOkAsync(this HttpClient client, long taskId, OffboardingTaskStatus status, string? justification = null) =>
        client.ResolveAsync(taskId, status, justification).ShouldBeAsync<OffboardingTaskResponse>(HttpStatusCode.OK);

    /// <summary>Resolves as done every task still pending now; tasks already resolved keep their resolution.</summary>
    public static async Task ResolveAllAsync(this HttpClient client, OffboardingDetail offboarding)
    {
        var current = await client.OffboardingAsync(offboarding.Id);
        foreach (var task in current.Tasks.Where(t => t.Status == OffboardingTaskStatus.Pending))
        {
            await client.ResolveOkAsync(task.Id, OffboardingTaskStatus.Done);
        }
    }

    public static OffboardingTaskResponse Task(this OffboardingDetail offboarding, OffboardingTaskKind kind, long itemId) =>
        offboarding.Tasks.Single(t => t.Kind == kind && t.Item.Id == itemId);

    public static void ShouldHaveTask(this OffboardingDetail offboarding, OffboardingTaskKind kind, long itemId) =>
        offboarding.Tasks.ShouldContain(t => t.Kind == kind && t.Item.Id == itemId);
}
