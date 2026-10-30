using Azure.Identity;
using Deckard.Core.Sync;
using Deckard.Infrastructure.Options;
using Microsoft.Extensions.Options;
using Microsoft.Graph;
using Microsoft.Graph.Models;
using Microsoft.Kiota.Http.HttpClientLibrary.Middleware;
using Microsoft.Kiota.Http.HttpClientLibrary.Middleware.Options;

namespace Deckard.Infrastructure.Graph;

/// <summary>
/// Reads member accounts through Microsoft Graph with application permission User.Read.All (research R5, R6), and
/// the subscribed Microsoft 365 plans with Organization.Read.All (feature 003, research R8). GET only.
/// Resilience is the SDK retry handler (honours Retry-After) plus a 60 s total timeout; no second retry layer.
/// </summary>
public sealed class GraphEntraDirectoryReader : IEntraDirectoryReader, IDisposable
{
    private static readonly string[] SelectedFields =
        ["id", "displayName", "mail", "userPrincipalName", "jobTitle", "department", "accountEnabled", "assignedLicenses"];

    private readonly HttpClient httpClient;
    private readonly GraphServiceClient client;

    public GraphEntraDirectoryReader(IOptions<EntraOptions> options)
    {
        var entra = options.Value;
        var handlers = GraphClientFactory.CreateDefaultHandlers()
            .Where(handler => handler is not RetryHandler)
            .Append(new RetryHandler(new RetryHandlerOption { MaxRetry = 3, Delay = 2 }))
            .ToList();

        httpClient = GraphClientFactory.Create(handlers);
        httpClient.Timeout = TimeSpan.FromSeconds(60);

        var credential = new ClientSecretCredential(entra.TenantId, entra.ClientId, entra.ClientSecret);
        client = new GraphServiceClient(httpClient, credential, ["https://graph.microsoft.com/.default"]);
    }

    public async Task<IReadOnlyList<EntraUser>> ListMemberUsersAsync(CancellationToken cancellationToken)
    {
        var users = new List<EntraUser>();
        var page = await client.Users.GetAsync(request =>
        {
            request.QueryParameters.Filter = "userType eq 'Member'";
            request.QueryParameters.Select = SelectedFields;
        }, cancellationToken);

        if (page is null)
        {
            return users;
        }

        var iterator = PageIterator<User, UserCollectionResponse>.CreatePageIterator(client, page, user =>
        {
            users.Add(new EntraUser(
                Guid.Parse(user.Id!),
                user.DisplayName ?? user.UserPrincipalName ?? "",
                user.Mail,
                user.UserPrincipalName ?? "",
                user.JobTitle,
                user.Department,
                user.AccountEnabled ?? false,
                HasLicense: user.AssignedLicenses is { Count: > 0 },
                AssignedSkuIds: (user.AssignedLicenses ?? []).Where(l => l.SkuId is not null).Select(l => l.SkuId!.Value).ToList()));
            return true;
        });
        await iterator.IterateAsync(cancellationToken);
        return users;
    }

    public async Task<IReadOnlyList<EntraSku>> ListSubscribedSkusAsync(CancellationToken cancellationToken)
    {
        var response = await client.SubscribedSkus.GetAsync(cancellationToken: cancellationToken);

        return (response?.Value ?? [])
            .Where(sku => sku.SkuId is not null && sku.SkuPartNumber is not null)
            .Select(sku => new EntraSku(sku.SkuId!.Value, sku.SkuPartNumber!, sku.PrepaidUnits?.Enabled ?? 0))
            .ToList();
    }

    public void Dispose()
    {
        client.Dispose();
        httpClient.Dispose();
    }
}
