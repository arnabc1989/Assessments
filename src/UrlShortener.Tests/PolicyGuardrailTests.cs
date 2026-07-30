using UrlShortener.Api.Agent;
using Xunit;

namespace UrlShortener.Tests
{
    public class PolicyGuardrailTests
    {
        private readonly PolicyGuardrail _guardrail = new();

        [Fact]
        public void CheckUrlSafety_AllowsPublicUrl()
        {
            var result = _guardrail.CheckUrlSafety("https://example.com/page");
            Assert.True(result.Allowed);
        }

        [Fact]
        public void CheckUrlSafety_BlocksLocalhost()
        {
            var result = _guardrail.CheckUrlSafety("http://localhost:5000/admin");
            Assert.False(result.Allowed);
            Assert.Equal("UrlSafety", result.Rule);
        }

        [Theory]
        [InlineData("http://10.0.0.5/internal")]
        [InlineData("http://192.168.1.1/router")]
        [InlineData("http://172.16.0.1/service")]
        [InlineData("http://127.0.0.1/loopback")]
        public void CheckUrlSafety_BlocksPrivateOrReservedIpRanges(string url)
        {
            var result = _guardrail.CheckUrlSafety(url);
            Assert.False(result.Allowed);
        }

        [Fact]
        public void CheckUrlSafety_BlocksMalformedUrl()
        {
            var result = _guardrail.CheckUrlSafety("not-a-valid-url");
            Assert.False(result.Allowed);
        }

        [Fact]
        public void ScanForPii_AllowsCleanText()
        {
            var result = _guardrail.ScanForPii("Add analytics and reliability features to the URL shortener.");
            Assert.True(result.Allowed);
        }

        [Theory]
        [InlineData("Contact John at john.doe@example.com for details.")]
        [InlineData("His SSN is 123-45-6789.")]
        [InlineData("Call me at 555-123-4567.")]
        public void ScanForPii_BlocksTextContainingPii(string text)
        {
            var result = _guardrail.ScanForPii(text);
            Assert.False(result.Allowed);
            Assert.Equal("PiiScan", result.Rule);
        }

        [Fact]
        public void CheckChangeControl_AllowsGreenfieldWithoutApproval()
        {
            var result = _guardrail.CheckChangeControl("Greenfield", touchesProductionEndpoint: true, humanApproved: false);
            Assert.True(result.Allowed);
        }

        [Fact]
        public void CheckChangeControl_BlocksBrownfieldProductionChangeWithoutApproval()
        {
            var result = _guardrail.CheckChangeControl("Brownfield", touchesProductionEndpoint: true, humanApproved: false);
            Assert.False(result.Allowed);
            Assert.Equal("ChangeControl", result.Rule);
        }

        [Fact]
        public void CheckChangeControl_AllowsBrownfieldProductionChangeWithApproval()
        {
            var result = _guardrail.CheckChangeControl("Brownfield", touchesProductionEndpoint: true, humanApproved: true);
            Assert.True(result.Allowed);
        }
    }
}
