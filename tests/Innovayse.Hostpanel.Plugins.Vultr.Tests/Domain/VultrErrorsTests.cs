using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Innovayse.Hostpanel.Plugins.Vultr.Domain;
using Innovayse.Hostpanel.Plugins.Vultr.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Vultr.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.Vultr.Tests.Domain;

/// <summary>
/// What an error answer of Vultr means: only the HTTP status together with the status the body repeats decides, so an
/// answer of a proxy in front of the platform is never taken for a refusal.
/// </summary>
public sealed class VultrErrorsTests
{
    /// <summary>
    /// The answers that are clear, final refusals map to their failure.
    /// </summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="expected">The failure the answer means.</param>
    [Theory]
    [InlineData(HttpStatusCode.NotFound, VultrFailure.NotFound)]
    [InlineData(HttpStatusCode.Unauthorized, VultrFailure.AccessDenied)]
    [InlineData(HttpStatusCode.Forbidden, VultrFailure.AccessDenied)]
    public void Classify_StatusRepeatedInTheBody_IsAClearRefusal(HttpStatusCode status, VultrFailure expected)
    {
        Assert.Equal(expected, VultrErrors.Classify(status, (int)status));
    }

    /// <summary>
    /// A body without the status, or with another status, is not Vultr's own answer, so nothing is concluded from it.
    /// </summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="bodyStatus">The status of the body, or <see langword="null"/> for none.</param>
    [Theory]
    [InlineData(HttpStatusCode.NotFound, null)]
    [InlineData(HttpStatusCode.NotFound, 500)]
    [InlineData(HttpStatusCode.Unauthorized, null)]
    [InlineData(HttpStatusCode.Forbidden, 401)]
    public void Classify_BodyDoesNotRepeatTheStatus_IsNotClassified(HttpStatusCode status, int? bodyStatus)
    {
        Assert.Null(VultrErrors.Classify(status, bodyStatus));
    }

    /// <summary>
    /// A rate limit, a server error and any other client error are never final refusals, even when the body repeats
    /// them.
    /// </summary>
    /// <param name="status">The HTTP status.</param>
    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.Conflict)]
    [InlineData(HttpStatusCode.UnprocessableEntity)]
    public void Classify_OtherStatuses_AreNotClassified(HttpStatusCode status)
    {
        Assert.Null(VultrErrors.Classify(status, (int)status));
    }

    /// <summary>
    /// An answer that is not a clear refusal is told apart by its status: a rate limit, a server error, or any other
    /// answer the plugin cannot act on.
    /// </summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="expected">The kind of failure.</param>
    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, VultrApiFailureKind.RateLimited)]
    [InlineData(HttpStatusCode.InternalServerError, VultrApiFailureKind.ServerError)]
    [InlineData(HttpStatusCode.BadGateway, VultrApiFailureKind.ServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable, VultrApiFailureKind.ServerError)]
    [InlineData(HttpStatusCode.BadRequest, VultrApiFailureKind.Unexpected)]
    [InlineData(HttpStatusCode.Conflict, VultrApiFailureKind.Unexpected)]
    [InlineData(HttpStatusCode.Found, VultrApiFailureKind.Unexpected)]
    public void KindOf_Status_TellsARateLimitAndAServerErrorApart(HttpStatusCode status, VultrApiFailureKind expected)
    {
        Assert.Equal(expected, VultrErrors.KindOf(status));
    }

    /// <summary>
    /// A refused key becomes the AccessDenied reason.
    /// </summary>
    [Fact]
    public void ToRefusal_AccessDenied_IsAccessDenied()
    {
        Assert.Equal(PanelRefusalReason.AccessDenied, VultrErrors.ToRefusal(VultrFailure.AccessDenied));
    }

    /// <summary>
    /// A missing resource has no refusal reason: where it is not expected, the plugin cannot act on it, so it throws.
    /// </summary>
    [Fact]
    public void ToRefusal_NotFound_Throws()
    {
        var thrown = Assert.Throws<VultrApiException>(() => VultrErrors.ToRefusal(VultrFailure.NotFound));

        Assert.Equal(VultrApiFailureKind.Unexpected, thrown.Kind);
    }
}
