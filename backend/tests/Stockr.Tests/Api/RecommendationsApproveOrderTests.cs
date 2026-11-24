using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using Stockr.Api.Controllers;
using Stockr.Application.Recommendations.Abstractions;
using Stockr.Application.Recommendations.Dtos;

namespace Stockr.Tests.Api;

[Trait("Category", "Phase5")]
public class RecommendationsApproveOrderTests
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
    public async Task Approve_ReturnsAccepted_WithOrderId_WhenPythonSucceeds()
    {
        // Arrange
        var mockService = new Mock<IRecommendationService>();
        mockService
            .Setup(s => s.ApproveAndExecuteAsync(1, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ApproveResult(
                Success: true,
                NotFound: false,
                AlreadyExecuted: false,
                OrderId: "ord-1",
                ErrorMessage: null));

        var controller = BuildController(mockService, userId: 1);

        // Act
        var result = await controller.Approve(1, CancellationToken.None);

        // Assert
        var accepted = Assert.IsType<AcceptedResult>(result);
        var value = accepted.Value;
        Assert.NotNull(value);
        // Check orderId property via dynamic or anonymous type reflection
        var orderId = value!.GetType().GetProperty("orderId")?.GetValue(value);
        Assert.Equal("ord-1", orderId);
    }

    [Fact]
    public async Task Approve_ReturnsOk_WithIdempotentTrue_WhenAlreadyExecuted()
    {
        // Arrange
        var mockService = new Mock<IRecommendationService>();
        mockService
            .Setup(s => s.ApproveAndExecuteAsync(1, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ApproveResult(
                Success: false,
                NotFound: false,
                AlreadyExecuted: true,
                OrderId: "ord-1",
                ErrorMessage: null));

        var controller = BuildController(mockService, userId: 1);

        // Act
        var result = await controller.Approve(1, CancellationToken.None);

        // Assert
        var ok = Assert.IsType<OkObjectResult>(result);
        var value = ok.Value;
        Assert.NotNull(value);
        var orderId = value!.GetType().GetProperty("orderId")?.GetValue(value);
        var idempotent = value!.GetType().GetProperty("idempotent")?.GetValue(value);
        Assert.Equal("ord-1", orderId);
        Assert.Equal(true, idempotent);
    }

    [Fact]
    public async Task Approve_ReturnsUnprocessableEntity_WhenTradabilityFails()
    {
        // Arrange
        var errorMessage = "AAPL is not currently tradable: position_closing_only";
        var mockService = new Mock<IRecommendationService>();
        mockService
            .Setup(s => s.ApproveAndExecuteAsync(1, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ApproveResult(
                Success: false,
                NotFound: false,
                AlreadyExecuted: false,
                OrderId: null,
                ErrorMessage: errorMessage));

        var controller = BuildController(mockService, userId: 1);

        // Act
        var result = await controller.Approve(1, CancellationToken.None);

        // Assert
        var unprocessable = Assert.IsType<UnprocessableEntityObjectResult>(result);
        Assert.Equal(422, unprocessable.StatusCode);
        var value = unprocessable.Value;
        Assert.NotNull(value);
        var error = value!.GetType().GetProperty("error")?.GetValue(value);
        Assert.Equal(errorMessage, error);
    }

    [Fact]
    public async Task Approve_ReturnsNotFound_WhenRecommendationNotFound()
    {
        // Arrange
        var mockService = new Mock<IRecommendationService>();
        mockService
            .Setup(s => s.ApproveAndExecuteAsync(999, 1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ApproveResult(
                Success: false,
                NotFound: true,
                AlreadyExecuted: false,
                OrderId: null,
                ErrorMessage: null));

        var controller = BuildController(mockService, userId: 1);

        // Act
        var result = await controller.Approve(999, CancellationToken.None);

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }
}
