using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using AuditTrailReview.Engine.AI;
using AuditTrailReview.Engine.Security;
using AuditTrailReview.Model;
using Microsoft.Extensions.Configuration;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AuditTrailReview.UnitTest.Engine
{
    /// <summary>
    /// Unit tests for <see cref="OpenAIService.DescribeUnusableCredentials"/>, which
    /// Pages/Scan/Details uses to stop promising an AI review ("Give us a few seconds...") on an
    /// installation where the queued AI job can only fail -- e.g. a fresh Docker/VPS install with
    /// no API key saved.
    /// </summary>
    [TestClass]
    public class OpenAIServiceCredentialsTests
    {
        private static IConfiguration CreateConfiguration(params (string Key, string? Value)[] values)
        {
            var dict = new Dictionary<string, string?>();
            foreach (var (key, value) in values) dict[key] = value;
            return new ConfigurationBuilder().AddInMemoryCollection(dict).Build();
        }

        private static string NewMasterKey() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

        [TestMethod]
        public void DescribeUnusableCredentials_NoKeyAnywhere_ReturnsNoKeyReason()
        {
            var reason = OpenAIService.DescribeUnusableCredentials(new AiSettings(), CreateConfiguration());

            Assert.AreEqual("No AI API key is configured.", reason);
        }

        [TestMethod]
        public void DescribeUnusableCredentials_NoAiSettingsRowAndNoKey_ReturnsNoKeyReason()
        {
            var reason = OpenAIService.DescribeUnusableCredentials(null, CreateConfiguration());

            Assert.AreEqual("No AI API key is configured.", reason);
        }

        [TestMethod]
        public void DescribeUnusableCredentials_KeyInConfiguration_ReturnsNull()
        {
            var configuration = CreateConfiguration(("OpenAI:ApiKey", "sk-test"));

            var reason = OpenAIService.DescribeUnusableCredentials(new AiSettings(), configuration);

            Assert.IsNull(reason);
        }

        [TestMethod]
        public void DescribeUnusableCredentials_LegacyOpenAIApiKeyInConfiguration_ReturnsNull()
        {
            var configuration = CreateConfiguration(("OpenAIApiKey", "sk-test"));

            var reason = OpenAIService.DescribeUnusableCredentials(new AiSettings(), configuration);

            Assert.IsNull(reason);
        }

        [TestMethod]
        public void DescribeUnusableCredentials_StoredKeyDecryptsWithSameMasterKey_ReturnsNull()
        {
            var configuration = CreateConfiguration(("Security:EncryptionKey", NewMasterKey()));
            var settings = new AiSettings { ApiKeyEncrypted = ApiKeyProtector.Encrypt("sk-test", configuration) };

            var reason = OpenAIService.DescribeUnusableCredentials(settings, configuration);

            Assert.IsNull(reason);
        }

        [TestMethod]
        public void DescribeUnusableCredentials_StoredKeyWithDifferentMasterKey_ReturnsDecryptReason()
        {
            var savedWith = CreateConfiguration(("Security:EncryptionKey", NewMasterKey()));
            var settings = new AiSettings { ApiKeyEncrypted = ApiKeyProtector.Encrypt("sk-test", savedWith) };
            var readWith = CreateConfiguration(("Security:EncryptionKey", NewMasterKey()));

            var reason = OpenAIService.DescribeUnusableCredentials(settings, readWith);

            Assert.IsNotNull(reason);
            StringAssert.Contains(reason, "can't be decrypted");
        }

        [TestMethod]
        public void DescribeUnusableCredentials_StoredKeyButNoMasterKey_ReturnsDecryptReason()
        {
            var savedWith = CreateConfiguration(("Security:EncryptionKey", NewMasterKey()));
            var settings = new AiSettings { ApiKeyEncrypted = ApiKeyProtector.Encrypt("sk-test", savedWith) };

            var reason = OpenAIService.DescribeUnusableCredentials(settings, CreateConfiguration());

            Assert.IsNotNull(reason);
            StringAssert.Contains(reason, "Security:EncryptionKey");
        }

        [TestMethod]
        public void DescribeUnusableCredentials_AzureProviderWithoutEndpoint_ReturnsEndpointReason()
        {
            var configuration = CreateConfiguration(("OpenAI:ApiKey", "sk-test"));
            var settings = new AiSettings { Provider = AiProvider.AzureOpenAI, Endpoint = null };

            var reason = OpenAIService.DescribeUnusableCredentials(settings, configuration);

            Assert.IsNotNull(reason);
            StringAssert.Contains(reason, "endpoint");
        }
    }
}
