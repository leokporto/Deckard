using System.Net;
using Deckard.Api.Contracts;
using Deckard.IntegrationTests.Infrastructure;
using Deckard.IntegrationTests.Licenses;

namespace Deckard.IntegrationTests.Access;

/// <summary>Request builders and response helpers shared by the access tests.</summary>
public static class AccessRequests
{
    public static SystemRequest NewSystem(string name = "ERP", string? description = "Sistema de gestão") => new(name, description, null);

    public static AccessGrantRequest AccessTo(long systemId, long personId, string account = "joao.silva", DateOnly? start = null) =>
        new(systemId, personId, account, start, null);

    public static Task<AccessSystemDetail> CreateSystemAsync(this HttpClient client, SystemRequest request) =>
        client.PostJsonAsync("/api/access-systems", request).ShouldBeAsync<AccessSystemDetail>(HttpStatusCode.Created);

    public static Task<AccessSystemDetail> SystemDetailAsync(this HttpClient client, long id) =>
        client.Get($"/api/access-systems/{id}").ShouldBeAsync<AccessSystemDetail>(HttpStatusCode.OK);

    public static Task<HttpResponseMessage> GrantAccessAsync(this HttpClient client, AccessGrantRequest request) =>
        client.PostJsonAsync("/api/access-grants", request);

    public static Task<AccessGrantResponse> GrantAccessOkAsync(this HttpClient client, AccessGrantRequest request) =>
        client.GrantAccessAsync(request).ShouldBeAsync<AccessGrantResponse>(HttpStatusCode.Created);

    public static Task<AccessGrantResponse[]> PersonAccessesAsync(this HttpClient client, long personId) =>
        client.Get($"/api/persons/{personId}/accesses").ShouldBeAsync<AccessGrantResponse[]>(HttpStatusCode.OK);
}
