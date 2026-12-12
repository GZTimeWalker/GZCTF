using System;
using GZCTF.Controllers;
using GZCTF.Utils;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Xunit;

namespace GZCTF.Test.UnitTests.Account;

public sealed class EmailLinkTests
{
    [Fact]
    public void BuildEmailLink_EscapesQueryParameters()
    {
        const string email = "alice~1@example.com";
        const string token = "tok+with/special=chars==";
        Assert.Contains('+', Codec.Base64.Encode(email));

        var link = AccountController.BuildEmailLink("https", new HostString("ctf.example.com"), "reset", token,
            email);

        var query = QueryHelpers.ParseQuery(new Uri(link).Query);
        Assert.Equal(token, query["token"].ToString());
        Assert.Equal(email, Codec.Base64.Decode(query["email"].ToString()));
        Assert.Equal("https://ctf.example.com/account/reset", new Uri(link).GetLeftPart(UriPartial.Path));
    }
}
