using System.Net;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using MajiLedger.Application.Common.Exceptions;
using MajiLedger.Application.Features.Payments;
using MajiLedger.Domain.Entities;
using MajiLedger.Domain.Enums;
using MajiLedger.Infrastructure.Persistence;
using MajiLedger.Infrastructure.Services;
using MajiLedger.WebAPI.Controllers;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace MajiLedger.Tests.Integration;

public class DarajaAndSmsIntegrationTests
{
    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, string?, HttpResponseMessage> responder)
        : HttpMessageHandler
    {
        public List<(Uri? Uri, HttpMethod Method, string? Body, HttpRequestMessage Request)> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content != null ? await request.Content.ReadAsStringAsync(cancellationToken) : null;
            Requests.Add((request.RequestUri, request.Method, body, request));
            return responder(request, body);
        }
    }

    private sealed class StubSender : ISender
    {
        public List<object> SentRequests { get; } = [];

        public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
        {
            SentRequests.Add(request);
            return Task.FromResult(default(TResponse)!);
        }

        public Task Send<TRequest>(TRequest request, CancellationToken cancellationToken = default) where TRequest : IRequest
        {
            SentRequests.Add(request);
            return Task.CompletedTask;
        }

        public Task<object?> Send(object request, CancellationToken cancellationToken = default)
        {
            SentRequests.Add(request);
            return Task.FromResult<object?>(null);
        }

        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }

    [Theory]
    [InlineData("0712345678", "254712345678")]
    [InlineData("+254712345678", "254712345678")]
    [InlineData("254712345678", "254712345678")]
    [InlineData("0112345678", "254112345678")]
    public void Daraja_NormalizeKenyanMsisdn_FormatsCorrectly(string input, string expected)
    {
        DarajaPaymentGatewayService.NormalizeKenyanMsisdn(input).Should().Be(expected);
    }

    [Theory]
    [InlineData("0712345678", "+254712345678")]
    [InlineData("254712345678", "+254712345678")]
    [InlineData("+254712345678", "+254712345678")]
    [InlineData("0112345678", "+254112345678")]
    public void AfricasTalking_NormalizeE164KenyanPhone_FormatsCorrectly(string input, string expected)
    {
        AfricasTalkingSmsGatewayService.NormalizeE164KenyanPhone(input).Should().Be(expected);
    }

    [Fact]
    public async Task Daraja_InitiatePushAsync_AcquiresAndCachesOAuthToken_AndReturnsCheckoutId()
    {
        var oauthCount = 0;
        var handler = new StubHttpMessageHandler((req, body) =>
        {
            if (req.RequestUri!.AbsolutePath.Contains("oauth/v1/generate"))
            {
                oauthCount++;
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("""{"access_token":"tok_123456","expires_in":"3599"}""", Encoding.UTF8, "application/json")
                };
            }

            if (req.RequestUri!.AbsolutePath.Contains("mpesa/stkpush/v1/processrequest"))
            {
                using var doc = JsonDocument.Parse(body!);
                doc.RootElement.GetProperty("BusinessShortCode").GetString().Should().Be("174379");
                doc.RootElement.GetProperty("PartyA").GetString().Should().Be("254712345678");
                doc.RootElement.GetProperty("PhoneNumber").GetString().Should().Be("254712345678");
                doc.RootElement.GetProperty("Amount").GetInt32().Should().Be(150);
                doc.RootElement.GetProperty("AccountReference").GetString().Should().Be("015211020317");

                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        """{"MerchantRequestID":"MR-1","CheckoutRequestID":"ws_CO_LIVE_999","ResponseCode":"0","ResponseDescription":"Success","CustomerMessage":"Success"}""",
                        Encoding.UTF8, "application/json")
                };
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var options = Options.Create(new DarajaOptions
        {
            Enabled = true,
            Environment = "Sandbox",
            ConsumerKey = "ck_test",
            ConsumerSecret = "cs_test",
            BusinessShortCode = "174379",
            Passkey = "pk_test",
            CallbackUrl = "https://example.com/api/v1/payments/daraja/stk-callback"
        });

        var client = new HttpClient(handler) { BaseAddress = new Uri("https://sandbox.safaricom.co.ke/") };
        var service = new DarajaPaymentGatewayService(client, options, NullLogger<DarajaPaymentGatewayService>.Instance);

        var checkout1 = await service.InitiatePushAsync(PaymentChannel.MpesaPaybill, "0712345678", 150m, "0152110203170");
        var checkout2 = await service.InitiatePushAsync(PaymentChannel.MpesaPaybill, "+254712345678", 150m, "0152110203170");

        checkout1.Should().Be("ws_CO_LIVE_999");
        checkout2.Should().Be("ws_CO_LIVE_999");
        oauthCount.Should().Be(1); // OAuth token cached across consecutive calls
    }

    [Fact]
    public async Task Daraja_QueryStkPushStatusAsync_HandlesPendingAndCompletedStates()
    {
        var callIndex = 0;
        var handler = new StubHttpMessageHandler((req, _) =>
        {
            if (req.RequestUri!.AbsolutePath.Contains("oauth/v1/generate"))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("""{"access_token":"tok_abc","expires_in":"3599"}""", Encoding.UTF8, "application/json")
                };
            }

            callIndex++;
            if (callIndex == 1)
            {
                return new HttpResponseMessage(HttpStatusCode.InternalServerError)
                {
                    Content = new StringContent("""{"errorCode":"500.001.1001","errorMessage":"The transaction is being processed"}""", Encoding.UTF8, "application/json")
                };
            }

            if (callIndex == 2)
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("""{"ResponseCode":"0","ResultCode":"4999","ResultDesc":"The transaction is still under processing"}""", Encoding.UTF8, "application/json")
                };
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"ResponseCode":"0","ResultCode":"0","ResultDesc":"The service request is processed successfully."}""", Encoding.UTF8, "application/json")
            };
        });

        var options = Options.Create(new DarajaOptions
        {
            Enabled = true,
            Environment = "Sandbox",
            ConsumerKey = "ck",
            ConsumerSecret = "cs",
            BusinessShortCode = "174379",
            Passkey = "pk",
            CallbackUrl = "https://example.com/callback"
        });

        var client = new HttpClient(handler) { BaseAddress = new Uri("https://sandbox.safaricom.co.ke/") };
        var service = new DarajaPaymentGatewayService(client, options, NullLogger<DarajaPaymentGatewayService>.Instance);

        var pending = await service.QueryStkPushStatusAsync("ws_CO_1");
        pending.IsCompleted.Should().BeFalse();

        var stillProcessing = await service.QueryStkPushStatusAsync("ws_CO_1");
        stillProcessing.IsCompleted.Should().BeFalse();

        var completed = await service.QueryStkPushStatusAsync("ws_CO_1");
        completed.IsCompleted.Should().BeTrue();
        completed.Succeeded.Should().BeTrue();
        completed.ResultCode.Should().Be("0");
    }

    [Fact]
    public async Task AfricasTalkingSms_SendSmsAsync_PostsFormWithApiKeyAndReturnsMessageId()
    {
        var handler = new StubHttpMessageHandler((req, body) =>
        {
            req.Headers.GetValues("apiKey").Should().Contain("at_key_secret");
            body.Should().Contain("username=sandbox");
            body.Should().Contain("to=%2B254712345678");
            body.Should().Contain("from=MAJILEDGER");

            return new HttpResponseMessage(HttpStatusCode.Created)
            {
                Content = new StringContent(
                    """{"SMSMessageData":{"Message":"Sent to 1/1 Total Cost: KES 0.8000","Recipients":[{"statusCode":101,"number":"+254712345678","status":"Success","cost":"KES 0.8000","messageId":"ATXid_998877"}]}}""",
                    Encoding.UTF8, "application/json")
            };
        });

        var options = Options.Create(new SmsGatewayOptions
        {
            Enabled = true,
            Environment = "Sandbox",
            Username = "sandbox",
            ApiKey = "at_key_secret",
            SenderId = "MAJILEDGER"
        });

        var client = new HttpClient(handler);
        var sms = new AfricasTalkingSmsGatewayService(client, options, NullLogger<AfricasTalkingSmsGatewayService>.Instance);

        var messageId = await sms.SendSmsAsync("0712345678", "Your token is 1234-5678");
        messageId.Should().Be("ATXid_998877");
    }

    [Fact]
    public async Task PaymentsController_DarajaStkCallback_ParsesSafaricomPayloadAndDispatchesConfirmCommand()
    {
        var dbOpts = new DbContextOptionsBuilder<MajiLedgerDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var db = new MajiLedgerDbContext(dbOpts);

        var sender = new StubSender();
        var controller = new PaymentsController(sender, db, NullLogger<PaymentsController>.Instance);

        var safaricomPayload = JsonSerializer.Deserialize<JsonElement>("""
        {
          "Body": {
            "stkCallback": {
              "MerchantRequestID": "29115-34620561-1",
              "CheckoutRequestID": "ws_CO_191220191020363925",
              "ResultCode": 0,
              "ResultDesc": "The service request is processed successfully.",
              "CallbackMetadata": {
                "Item": [
                  { "Name": "Amount", "Value": 250.00 },
                  { "Name": "MpesaReceiptNumber", "Value": "NLJ7RT61SV" },
                  { "Name": "TransactionDate", "Value": 20261216102036 },
                  { "Name": "PhoneNumber", "Value": 254712345678 }
                ]
              }
            }
          }
        }
        """);

        var result = await controller.DarajaStkCallback(safaricomPayload, CancellationToken.None);
        result.Should().BeOfType<OkObjectResult>();

        sender.SentRequests.Should().ContainSingle();
        var cmd = sender.SentRequests[0].Should().BeOfType<ConfirmPaymentCommand>().Subject;
        cmd.ProviderCheckoutId.Should().Be("ws_CO_191220191020363925");
        cmd.ProviderRef.Should().Be("NLJ7RT61SV");
        cmd.AmountConfirmed.Should().Be(250m);
        cmd.Succeeded.Should().BeTrue();
    }

    [Fact]
    public async Task PaymentsController_DarajaC2BValidation_ValidatesMeterNumber()
    {
        var dbOpts = new DbContextOptionsBuilder<MajiLedgerDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var db = new MajiLedgerDbContext(dbOpts);
        db.Meters.Add(Meter.Create("0152110203170", MeterType.Prepaid, createdBy: "test"));
        await db.SaveChangesAsync();

        var controller = new PaymentsController(new StubSender(), db, NullLogger<PaymentsController>.Instance);

        var validPayload = JsonSerializer.Deserialize<JsonElement>("""
        {
          "TransactionType": "Pay Bill",
          "TransID": "RKTQDM7W6S",
          "TransTime": "20261216103000",
          "TransAmount": "100.00",
          "BusinessShortCode": "600999",
          "BillRefNumber": "0152110203170",
          "MSISDN": "254712345678"
        }
        """);

        var okResult = await controller.DarajaC2BValidation(validPayload, CancellationToken.None) as OkObjectResult;
        JsonSerializer.Serialize(okResult!.Value).Should().Contain("\"ResultCode\":0");

        var invalidPayload = JsonSerializer.Deserialize<JsonElement>("""
        {
          "TransAmount": "100.00",
          "BillRefNumber": "UNKNOWN-METER"
        }
        """);

        var rejectResult = await controller.DarajaC2BValidation(invalidPayload, CancellationToken.None) as OkObjectResult;
        JsonSerializer.Serialize(rejectResult!.Value).Should().Contain("C2B00012");
    }

    [Fact]
    public async Task Daraja_InitiateStkPush_RefreshesTokenOnceOn404InvalidAccessToken_AndThrowsExternalGatewayException()
    {
        var oauthCount = 0;
        var stkCount = 0;
        var handler = new StubHttpMessageHandler((req, _) =>
        {
            if (req.RequestUri!.AbsolutePath.Contains("oauth/v1/generate"))
            {
                oauthCount++;
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent($$"""{"access_token":"tok_{{oauthCount}}","expires_in":"3599"}""", Encoding.UTF8, "application/json")
                };
            }

            if (req.RequestUri!.AbsolutePath.Contains("mpesa/stkpush/v1/processrequest"))
            {
                stkCount++;
                return new HttpResponseMessage(HttpStatusCode.NotFound)
                {
                    Content = new StringContent("""{"errorCode":"404.001.03","errorMessage":"Invalid Access Token"}""", Encoding.UTF8, "application/json")
                };
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var options = Options.Create(new DarajaOptions
        {
            Enabled = true,
            Environment = "Sandbox",
            ConsumerKey = "ck",
            ConsumerSecret = "cs",
            BusinessShortCode = "174379",
            Passkey = "pk",
            CallbackUrl = "https://example.com/api/v1/payments/daraja/stk-callback"
        });

        var client = new HttpClient(handler) { BaseAddress = new Uri("https://sandbox.safaricom.co.ke/") };
        var service = new DarajaPaymentGatewayService(client, options, NullLogger<DarajaPaymentGatewayService>.Instance);

        var act = () => service.InitiateStkPushDetailedAsync("0712345678", 10m, "0152110203170");
        var ex = await act.Should().ThrowAsync<ExternalGatewayException>();
        ex.Which.ErrorCode.Should().Be("404.001.03");
        ex.Which.Message.Should().Contain("Lipa Na M-Pesa Sandbox");
        oauthCount.Should().Be(2);
        stkCount.Should().Be(2);
    }

    [Fact]
    public async Task Daraja_RegisterC2BUrls_RejectsLocalhostWithValidationException()
    {
        var handler = new StubHttpMessageHandler((_, _) => new HttpResponseMessage(HttpStatusCode.OK));
        var options = Options.Create(new DarajaOptions
        {
            Enabled = true,
            Environment = "Sandbox",
            ConsumerKey = "ck",
            ConsumerSecret = "cs",
            BusinessShortCode = "174379"
        });

        var client = new HttpClient(handler) { BaseAddress = new Uri("https://sandbox.safaricom.co.ke/") };
        var service = new DarajaPaymentGatewayService(client, options, NullLogger<DarajaPaymentGatewayService>.Instance);

        var act = () => service.RegisterC2BUrlsAsync(
            "http://localhost:3000/api/v1/payments/daraja/c2b/validation",
            "http://localhost:3000/api/v1/payments/daraja/c2b/confirmation");

        await act.Should().ThrowAsync<ValidationException>().WithMessage("*public HTTPS URL*");
    }

    [Fact]
    public async Task AdvantaAfricaSms_SendSmsAsync_PostsJsonWithPartnerIdAndParsesSuccessResponse()
    {
        var handler = new StubHttpMessageHandler((req, body) =>
        {
            req.RequestUri!.ToString().Should().Be("https://quicksms.advantasms.com/api/services/sendsms/");
            using var doc = JsonDocument.Parse(body!);
            doc.RootElement.GetProperty("apikey").GetString().Should().Be("adv_secret_key");
            doc.RootElement.GetProperty("partnerID").GetString().Should().Be("18082");
            doc.RootElement.GetProperty("shortcode").GetString().Should().Be("SpaceKC");
            doc.RootElement.GetProperty("mobile").GetString().Should().Be("254712345678");
            doc.RootElement.GetProperty("message").GetString().Should().Contain("1234 5678");

            // Advanta sometimes returns "respose-code" without 'n'
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """{"responses":[{"respose-code":200,"response-description":"Success","mobile":254712345678,"messageid":8290842,"networkid":"1"}]}""",
                    Encoding.UTF8, "application/json")
            };
        });

        var options = Options.Create(new SmsGatewayOptions
        {
            Enabled = true,
            Provider = "AdvantaAfrica",
            Environment = "Production",
            PartnerId = "18082",
            SenderId = "SpaceKC",
            ApiKey = "adv_secret_key"
        });

        var client = new HttpClient(handler);
        var sms = new AdvantaAfricaSmsGatewayService(client, options, NullLogger<AdvantaAfricaSmsGatewayService>.Instance);

        var messageId = await sms.SendSmsAsync("0712345678", "MajiLedger: Token 1234 5678");
        messageId.Should().Be("8290842");
    }

    [Fact]
    public async Task AdvantaAfricaSms_SendSmsDetailedAsync_ReturnsFailureOnErrorCode()
    {
        var handler = new StubHttpMessageHandler((_, _) => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(
                """{"response-code":1004,"response-description":"Low bulk credits"}""",
                Encoding.UTF8, "application/json")
        });

        var options = Options.Create(new SmsGatewayOptions
        {
            Enabled = true,
            Provider = "AdvantaAfrica",
            Environment = "Production",
            PartnerId = "18082",
            SenderId = "AdvantaSMS",
            ApiKey = "adv_secret_key"
        });

        var client = new HttpClient(handler);
        var sms = new AdvantaAfricaSmsGatewayService(client, options, NullLogger<AdvantaAfricaSmsGatewayService>.Instance);

        var detail = await sms.SendSmsDetailedAsync("+254712345678", "Test SMS");
        detail.Success.Should().BeFalse();
        detail.ErrorMessage.Should().Contain("1004").And.Contain("Low bulk credits");
    }

    [Fact]
    public async Task AdvantaAfricaSms_SendSmsAsync_FallsBackToApprovedSenderIdOn1001Rejection()
    {
        var sentShortcodes = new List<string>();
        var handler = new StubHttpMessageHandler((_, body) =>
        {
            using var doc = JsonDocument.Parse(body!);
            var sc = doc.RootElement.GetProperty("shortcode").GetString()!;
            sentShortcodes.Add(sc);

            if (sc == "Maji Ledger")
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        """{"response-code":1001,"response-description":"Invalid sender id"}""",
                        Encoding.UTF8, "application/json")
                };
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """{"responses":[{"respose-code":200,"response-description":"Success","mobile":254712345678,"messageid":9911223}]}""",
                    Encoding.UTF8, "application/json")
            };
        });

        var options = Options.Create(new SmsGatewayOptions
        {
            Enabled = true,
            Provider = "AdvantaAfrica",
            Environment = "Production",
            PartnerId = "18082",
            SenderId = "Maji Ledger",
            FallbackSenderId = "SpaceKC",
            ApiKey = "adv_secret_key"
        });

        var client = new HttpClient(handler);
        var sms = new AdvantaAfricaSmsGatewayService(client, options, NullLogger<AdvantaAfricaSmsGatewayService>.Instance);

        var messageId = await sms.SendSmsAsync("0712345678", "MajiLedger: Token 1111-2222");
        messageId.Should().Be("9911223");
        sentShortcodes.Should().Equal("Maji Ledger", "SpaceKC");

        // Admin diagnostic dispatch reports the exact primary rejection instead of hiding it
        var detail = await sms.SendSmsDetailedAsync("0712345678", "Diagnostic SMS");
        detail.Success.Should().BeFalse();
        detail.SenderId.Should().Be("Maji Ledger");
        detail.ErrorMessage.Should().Contain("1001");
    }
}
