using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace SIMS.Tests.EndToEnd
{
    public class SimsWebEndpointsE2ETests : IClassFixture<WebApplicationFactory<Program>>
    {
        private readonly WebApplicationFactory<Program> _factory;

        public SimsWebEndpointsE2ETests(WebApplicationFactory<Program> factory)
        {
            _factory = factory;
        }

        [Fact]
        public async Task GetLogin_ReturnsSuccessAndHtmlContent()
        {
            // Arrange
            var client = _factory.CreateClient();

            // Act
            var response = await client.GetAsync("/Auth/Login");

            // Assert
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("text/html; charset=utf-8", response.Content.Headers.ContentType?.ToString());
        }

        [Fact]
        public async Task PostImportAdmissionCsv_Unauthenticated_RedirectsToLogin()
        {
            // Arrange
            var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false
            });

            // Act
            var response = await client.PostAsync("/Admin/ImportAdmissionCsv", content: null);

            // Assert
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.NotNull(response.Headers.Location);
            Assert.Equal("/Auth/Login", response.Headers.Location.IsAbsoluteUri
                ? response.Headers.Location.AbsolutePath
                : response.Headers.Location.OriginalString.Split('?')[0]);
        }
    }
}