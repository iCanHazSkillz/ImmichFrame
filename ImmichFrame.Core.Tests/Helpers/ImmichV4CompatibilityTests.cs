using System.Net;
using System.Text;
using ImmichFrame.Core.Api;
using NUnit.Framework;

namespace ImmichFrame.Core.Tests.Helpers;

/// <summary>
/// Immich v4 changed several response shapes: search responses no longer include
/// <c>albums</c>, <c>assets.facets</c> or <c>assets.total</c> (immich-app/immich#33936), and
/// fields that used to be empty strings are now <c>null</c> (immich-app/immich#33520).
/// These tests run the generated client against v3- and v4-shaped payloads so both
/// server generations keep deserializing.
/// </summary>
[TestFixture]
public class ImmichV4CompatibilityTests
{
    private const string AssetJson = """
        {
          "id": "9b6e1b3a-588c-42c3-ade6-cfc204cc93bd",
          "checksum": "c2hhMQ==",
          "createdAt": "2026-01-01T00:00:00.000Z",
          "duration": null,
          "height": 3000,
          "width": 4000,
          "thumbhash": null,
          "fileCreatedAt": "2026-01-01T00:00:00.000Z",
          "fileModifiedAt": "2026-01-01T00:00:00.000Z",
          "localDateTime": "2026-01-01T00:00:00.000Z",
          "updatedAt": "2026-01-01T00:00:00.000Z",
          "hasMetadata": true,
          "isArchived": false,
          "isEdited": false,
          "isFavorite": false,
          "isOffline": false,
          "isTrashed": false,
          "originalFileName": "photo.jpg",
          "originalPath": "/data/library/photo.jpg",
          "ownerId": "6c85039a-7e2a-493a-8f7a-131527405932",
          "type": "IMAGE",
          "visibility": "timeline"
        }
        """;

    private const string UserV4Json = """
        {
          "id": "6c85039a-7e2a-493a-8f7a-131527405932",
          "email": "owner@example.com",
          "name": null,
          "profileImagePath": null,
          "profileChangedAt": "2026-01-01T00:00:00.000Z",
          "avatarColor": "primary"
        }
        """;

    private static ImmichApi ClientReturning(string json)
    {
        var http = new HttpClient(new StubHandler(json)) { BaseAddress = new Uri("http://immich.test/api/") };
        return new ImmichApi(http) { BaseUrl = "http://immich.test/api" };
    }

    [Test]
    public async Task SearchAssets_AcceptsV4ResponseWithoutAlbumsFacetsOrTotal()
    {
        var api = ClientReturning($$"""
            { "assets": { "count": 1, "items": [{{AssetJson}}], "nextPage": null, "nextCursor": null } }
            """);

        var result = await api.SearchAssetsAsync(null, null, new MetadataSearchDto(), CancellationToken.None);

        Assert.That(result.Albums, Is.Null);
        Assert.That(result.Assets.Items, Has.Count.EqualTo(1));
        Assert.That(result.Assets.Facets, Is.Null);
    }

    [Test]
    public async Task SearchAssets_StillAcceptsV3ResponseWithAlbumsAndFacets()
    {
        var api = ClientReturning($$"""
            {
              "albums": { "count": 0, "facets": [], "items": [], "total": 0 },
              "assets": { "count": 1, "facets": [], "items": [{{AssetJson}}], "nextPage": null, "nextCursor": null, "total": 1 }
            }
            """);

        var result = await api.SearchAssetsAsync(null, null, new MetadataSearchDto(), CancellationToken.None);

        Assert.That(result.Albums, Is.Not.Null);
        Assert.That(result.Assets.Total, Is.EqualTo(1));
        Assert.That(result.Assets.Items, Has.Count.EqualTo(1));
    }

    [Test]
    public async Task GetAllAlbums_AcceptsV4NullDescriptionAndUserFields()
    {
        var api = ClientReturning($$"""
            [{
              "id": "7aa8c211-b920-47d0-b32c-40248f86f15e",
              "albumName": "Holidays",
              "albumThumbnailAssetId": null,
              "assetCount": 1,
              "createdAt": "2026-01-01T00:00:00.000Z",
              "updatedAt": "2026-01-01T00:00:00.000Z",
              "description": null,
              "hasSharedLink": false,
              "isActivityEnabled": true,
              "albumUsers": [{ "role": "viewer", "user": {{UserV4Json}} }],
              "shared": true
            }]
            """);

        var albums = await api.GetAllAlbumsAsync(null, null, null, null, null);

        Assert.That(albums.Single().AlbumName, Is.EqualTo("Holidays"));
        Assert.That(albums.Single().Description, Is.Null);
        Assert.That(albums.Single().AlbumUsers.Single().User.Name, Is.Null);
        Assert.That(albums.Single().AlbumUsers.Single().User.ProfileImagePath, Is.Null);
    }

    [Test]
    public async Task GetAssetInfo_AcceptsV4UnnamedPerson()
    {
        var asset = AssetJson.TrimEnd().TrimEnd('}') + """
            ,
              "people": [{
                "id": "5f3af531-86cb-41fd-8c97-55528dd61464",
                "name": null,
                "thumbnailPath": null,
                "birthDate": null,
                "isHidden": false,
                "otherPeople": [],
                "sharedBy": [],
                "sharedWith": []
              }]
            }
            """;
        var api = ClientReturning(asset);

        var result = await api.GetAssetInfoAsync(Guid.NewGuid(), null, null, CancellationToken.None);

        Assert.That(result.People.Single().Name, Is.Null);
    }

    private sealed class StubHandler(string json) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json"),
            });
    }
}
