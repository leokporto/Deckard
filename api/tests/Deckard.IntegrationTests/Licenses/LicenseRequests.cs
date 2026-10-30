using System.Net;
using Deckard.Api.Contracts;
using Deckard.Core.Licenses;
using Deckard.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Shouldly;

namespace Deckard.IntegrationTests.Licenses;

/// <summary>Request builders and response helpers shared by the license tests.</summary>
public static class LicenseRequests
{
    public static CreateLicenseRequest License(
        string name = "Advanced Installer",
        LicenseMetric metric = LicenseMetric.PerPerson,
        int? quantity = 2,
        LicenseOrigin? origin = LicenseOrigin.Retail,
        LicenseBilling? billing = LicenseBilling.FixedCost) =>
        new(LicenseKind.License, null, name, "Caphyon", metric, quantity, origin, billing, null, null, null,
            null, null, null, null, null, false, null);

    public static CreateLicenseRequest Package(string name = "Benefícios de parceiro", DateOnly? endDate = null) =>
        new(LicenseKind.Package, null, name, "Microsoft", null, null, LicenseOrigin.PartnerBenefit, null, null, endDate, null,
            null, null, null, null, null, false, null);

    public static UpdateLicenseRequest ToUpdate(LicenseDetail d) =>
        new(d.ParentId, d.Name, d.Vendor, d.Metric, d.Quantity, d.Origin, d.Billing, d.StartDate, d.EndDate, d.NextBillingDate,
            d.Cost, d.CostPeriod, d.Contract, d.PortalUrl, d.Holder?.PersonId, d.DevTestOnly, d.Notes);

    public static async Task<T> ShouldBeAsync<T>(this Task<HttpResponseMessage> request, HttpStatusCode status)
    {
        var response = await request;
        response.StatusCode.ShouldBe(status, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return (await response.ReadAsync<T>())!;
    }

    public static async Task<string> ShouldConflictAsync(this Task<HttpResponseMessage> request) =>
        (await request.ShouldBeAsync<ProblemDetails>(HttpStatusCode.Conflict)).Detail!;

    public static async Task ShouldBeBadRequestAsync(this Task<HttpResponseMessage> request)
    {
        var response = await request;
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    public static Task<LicenseDetail> CreateAsync(this HttpClient client, CreateLicenseRequest request) =>
        client.PostJsonAsync("/api/licenses", request).ShouldBeAsync<LicenseDetail>(HttpStatusCode.Created);

    public static Task<LicenseDetail> DetailAsync(this HttpClient client, long id) =>
        client.Get($"/api/licenses/{id}").ShouldBeAsync<LicenseDetail>(HttpStatusCode.OK);

    public static Task<HttpResponseMessage> GrantAsync(this HttpClient client, long licenseId, GrantRequest request) =>
        client.PostJsonAsync($"/api/licenses/{licenseId}/grants", request);

    public static Task<LicenseGrantResponse> GrantOkAsync(this HttpClient client, long licenseId, GrantRequest request) =>
        client.GrantAsync(licenseId, request).ShouldBeAsync<LicenseGrantResponse>(HttpStatusCode.Created);

    public static GrantRequest ToPerson(long personId, DateOnly? start = null) => new(personId, null, null, start, null);

    public static GrantRequest ToAsset(long assetId, int? units = null, DateOnly? start = null) => new(null, assetId, units, start, null);
}
