using System;
using System.Collections.Generic;
using GZCTF.Controllers;
using GZCTF.Models;
using GZCTF.Models.Request.Info;
using GZCTF.Utils;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using Org.BouncyCastle.Crypto.Parameters;
using Xunit;

namespace GZCTF.Test.UnitTests.Controllers;

public class TeamControllerTests
{
    [Fact]
    public void VerifySignature_RejectsOversizedPublicKey()
    {
        var controller = CreateController();
        var model = new SignatureVerifyModel
        {
            TeamToken = "1:AAAA",
            PublicKey = new string('A', Limits.GameKeyLength + 1)
        };

        var result = controller.VerifySignature(model);

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public void VerifySignature_RejectsMalformedSignature()
    {
        var keyPair = CryptoUtils.GenerateEd25519KeyPair();
        var publicKey = Convert.ToBase64String(((Ed25519PublicKeyParameters)keyPair.Public).GetEncoded());
        var controller = CreateController();
        var model = new SignatureVerifyModel
        {
            TeamToken = "1:not-base64!",
            PublicKey = publicKey
        };

        var result = controller.VerifySignature(model);

        Assert.IsType<BadRequestObjectResult>(result);
    }

    private static TeamController CreateController()
    {
        // VerifySignature only uses the localizer.
        return new TeamController(null!, null!, null!, null!, null!, null!, new FakeLocalizer());
    }

    private sealed class FakeLocalizer : IStringLocalizer<GZCTF.Program>
    {
        public LocalizedString this[string name] => new(name, name);

        public LocalizedString this[string name, params object[] arguments] => new(name, name);

        public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => [];
    }
}
