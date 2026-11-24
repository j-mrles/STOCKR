using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using Stockr.Api.Controllers;
using Stockr.Application.Recommendations.Abstractions;
using Stockr.Application.Recommendations.Dtos;
using Stockr.Domain.Trading;

namespace Stockr.Tests.Api;

[Trait("Category", "Phase4")]
public class RecommendationsControllerPhase4Tests
{
    private static RecommendationsController BuildController(Mock<IRecommendationService> mockService, int userId = 1)
    {
        var logger = new Mock<ILogger<RecommendationsController>>();
        var controller = new RecommendationsController(mockService.Object, logger.Object);

        var claims = new[] { new Claim(ClaimTypes.NameIdentifier, userId.ToString()) };
        var identity = new ClaimsIdentity(claims, "TestAuth");
        var principal = new ClaimsPrincipal(identity);

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = principal }
        };

        return controller;
    }

    [Fact]
    public async Task Approve_ReturnsAccepted_WhenRecommendationBelongsToUser()
    {
        // Arrange — Approve now calls ApproveAndExecuteAsync (Phase 5)
        var mockService = new Mock<IRecommendationService>();
        mockService
            .Setup(s => s.ApproveAndExecuteAsync(1, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ApproveResult(
                Success: true, NotFound: false, AlreadyExecuted: false, OrderId: "ord-1", ErrorMessage: null));

        var controller = BuildController(mockService, userId: 1);

        // Act
        var result = await controller.Approve(1, CancellationToken.None);

        // Assert
        Assert.IsType<AcceptedResult>(result);
    }

    [Fact]
    public async Task Reject_ReturnsAccepted_WhenRecommendationBelongsToUser()
    {
        // Arrange
        var mockService = new Mock<IRecommendationService>();
        mockService
            .Setup(s => s.SetStatusAsync(1, 1, "Rejected", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var controller = BuildController(mockService, userId: 1);

        // Act
        var result = await controller.Reject(1, CancellationToken.None);

        // Assert
        Assert.IsType<AcceptedResult>(result);
    }

    [Fact]
    public async Task Approve_ReturnsNotFound_WhenRecommendationDoesNotExist()
    {
        // Arrange — Approve now calls ApproveAndExecuteAsync (Phase 5)
        var mockService = new Mock<IRecommendationService>();
        mockService
            .Setup(s => s.ApproveAndExecuteAsync(999, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ApproveResult(
                Success: false, NotFound: true, AlreadyExecuted: false, OrderId: null, ErrorMessage: null));

        var controller = BuildController(mockService, userId: 1);

        // Act
        var result = await controller.Approve(999, CancellationToken.None);

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task Approve_ReturnsNotFound_WhenRecommendationBelongsToDifferentUser()
    {
        // Arrange — recommendation id=5 belongs to userId=2, not userId=1; Approve calls ApproveAndExecuteAsync (Phase 5)
        var mockService = new Mock<IRecommendationService>();
        mockService
            .Setup(s => s.ApproveAndExecuteAsync(5, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ApproveResult(
                Success: false, NotFound: true, AlreadyExecuted: false, OrderId: null, ErrorMessage: null));

        var controller = BuildController(mockService, userId: 1);

        // Act
        var result = await controller.Approve(5, CancellationToken.None);

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task ApproveAndExecuteAsync_CalledWithCorrectIds_AfterApprove()
    {
        // Arrange — Approve calls ApproveAndExecuteAsync (Phase 5); verify correct ids passed
        int? capturedId = null;
        int? capturedUserId = null;

        var mockService = new Mock<IRecommendationService>();
        mockService
            .Setup(s => s.ApproveAndExecuteAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Callback<int, int, CancellationToken>((id, uid, _) => { capturedId = id; capturedUserId = uid; })
            .ReturnsAsync(new ApproveResult(
                Success: true, NotFound: false, AlreadyExecuted: false, OrderId: "ord-1", ErrorMessage: null));

        var controller = BuildController(mockService, userId: 1);

        // Act
        await controller.Approve(1, CancellationToken.None);

        // Assert
        Assert.Equal(1, capturedId);
        Assert.Equal(1, capturedUserId);
    }

    [Fact]
    public async Task SetStatusAsync_SetsStatusRejected_AfterReject()
    {
        // Arrange
        string? capturedStatus = null;

        var mockService = new Mock<IRecommendationService>();
        mockService
            .Setup(s => s.SetStatusAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback<int, int, string, CancellationToken>((_, _, status, _) => capturedStatus = status)
            .ReturnsAsync(true);

        var controller = BuildController(mockService, userId: 1);

        // Act
        await controller.Reject(1, CancellationToken.None);

        // Assert
        Assert.Equal("Rejected", capturedStatus);
    }
}
