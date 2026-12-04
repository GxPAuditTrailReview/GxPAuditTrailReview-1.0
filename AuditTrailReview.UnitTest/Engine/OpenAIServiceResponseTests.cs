using System;
using System.Net;
using AuditTrailReview.Engine;
using AuditTrailReview.Engine.AI;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AuditTrailReview.UnitTest.Engine
{
    /// <summary>
    /// Unit tests for <see cref="OpenAIService.EnsureUsableChatResponse"/>. Before it existed, an
    /// error body or an empty reply from the AI provider went straight to
    /// ScanResultService.ParseOpenAIResponse, which returned empty text: the background job saved
    /// nothing, logged "AI analysis completed", and Pages/Scan/Details kept showing its "Give us a
    /// few seconds" placeholder with no Warning/Error anywhere (seen on the Docker/PostgreSQL VPS,
    /// where Test connection still passed).
    /// </summary>
    [TestClass]
    public class OpenAIServiceResponseTests
    {
        private const string ValidReply =
            "{\"choices\":[{\"message\":{\"role\":\"assistant\",\"content\":\"{\\\"insights\\\":\\\"a\\\",\\\"recommendations\\\":\\\"b\\\"}\"},\"finish_reason\":\"stop\"}]}";

        [TestMethod]
        public void EnsureUsableChatResponse_SuccessWithContent_DoesNotThrow()
        {
            OpenAIService.EnsureUsableChatResponse(HttpStatusCode.OK, ValidReply);

            var (insights, recommendations) = ScanResultService.ParseOpenAIResponse(ValidReply);
            Assert.AreEqual("a", insights);
            Assert.AreEqual("b", recommendations);
        }

        [TestMethod]
        public void EnsureUsableChatResponse_ErrorStatus_ThrowsWithProviderMessage()
        {
            const string body = "{\"error\":{\"message\":\"Unsupported value: 'temperature' does not support 0.2 with this model.\",\"type\":\"invalid_request_error\"}}";

            var ex = Assert.ThrowsExactly<InvalidOperationException>(
                () => OpenAIService.EnsureUsableChatResponse(HttpStatusCode.BadRequest, body));

            StringAssert.Contains(ex.Message, "400");
            StringAssert.Contains(ex.Message, "Unsupported value: 'temperature'");
        }

        [TestMethod]
        public void EnsureUsableChatResponse_RateLimitedWithNonJsonBody_ThrowsWithStatusAndBody()
        {
            var ex = Assert.ThrowsExactly<InvalidOperationException>(
                () => OpenAIService.EnsureUsableChatResponse(HttpStatusCode.TooManyRequests, "slow down"));

            StringAssert.Contains(ex.Message, "429");
            StringAssert.Contains(ex.Message, "slow down");
        }

        [TestMethod]
        public void EnsureUsableChatResponse_EmptyContentFinishReasonLength_ThrowsMaxOutputTokensHint()
        {
            // A reasoning model (gpt-5-mini) can spend the whole max_completion_tokens budget on
            // hidden reasoning and return an empty message.
            const string body = "{\"choices\":[{\"message\":{\"role\":\"assistant\",\"content\":\"\"},\"finish_reason\":\"length\"}]}";

            var ex = Assert.ThrowsExactly<InvalidOperationException>(
                () => OpenAIService.EnsureUsableChatResponse(HttpStatusCode.OK, body, maxOutputTokens: 1000));

            StringAssert.Contains(ex.Message, "Max output tokens = 1000");
        }

        [TestMethod]
        public void EnsureUsableChatResponse_NoChoices_Throws()
        {
            var ex = Assert.ThrowsExactly<InvalidOperationException>(
                () => OpenAIService.EnsureUsableChatResponse(HttpStatusCode.OK, "{\"choices\":[]}"));

            StringAssert.Contains(ex.Message, "no message content");
        }

        [TestMethod]
        public void EnsureUsableChatResponse_SuccessButNotJson_Throws()
        {
            var ex = Assert.ThrowsExactly<InvalidOperationException>(
                () => OpenAIService.EnsureUsableChatResponse(HttpStatusCode.OK, "<html>gateway</html>"));

            StringAssert.Contains(ex.Message, "not JSON");
        }
    }
}
