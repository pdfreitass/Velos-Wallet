using Velos.Domain.Reminders;

namespace Velos.Domain.Tests.Reminders;

/// <summary>RN9 e CA7 da spec 018: só os serviços de push dos navegadores, por https.</summary>
public class PushEndpointsTests
{
    [Theory]
    [InlineData("https://web.push.apple.com/QGuQyavXutnMrd2yTkNoLnobO2BJ2tWlU2O7xhBcWpUj")]
    [InlineData("https://fcm.googleapis.com/fcm/send/dOFHnVjhxi0:APA91bH")]
    [InlineData("https://updates.push.services.mozilla.com/wpush/v2/gAAAAABk")]
    [InlineData("https://wns2-bl2p.notify.windows.com/w/?token=BQYAAAB")]
    public void Browser_push_services_are_accepted(string endpoint) => Assert.True(PushEndpoints.IsAllowed(endpoint));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("http://web.push.apple.com/x")]
    [InlineData("HTTPS://web.push.apple.com/x")]
    [InlineData("https://exemplo.com/x")]
    [InlineData("https://push.apple.com.exemplo.com/x")]
    [InlineData("https://evilpush.apple.com.br/x")]
    [InlineData("https://push.apple.com/x")]
    [InlineData("https://fcm.googleapis.com:8443/x")]
    [InlineData("https://user:senha@fcm.googleapis.com/x")]
    [InlineData("https://127.0.0.1/x")]
    [InlineData("https://[::1]/x")]
    [InlineData("https://localhost/x")]
    [InlineData("ftp://fcm.googleapis.com/x")]
    [InlineData("nao é um endereço")]
    public void Anything_else_is_refused(string? endpoint) => Assert.False(PushEndpoints.IsAllowed(endpoint));

    [Fact]
    public void Too_long_is_refused() =>
        Assert.False(PushEndpoints.IsAllowed("https://web.push.apple.com/" + new string('a', 2048)));

    [Fact]
    public void Browser_keys_must_have_the_right_size()
    {
        // 65 bytes começando por 0x04 e 16 bytes, em base64url (os do exemplo do RFC 8291).
        Assert.True(PushEndpoints.IsValidPublicKey("BCVxsr7N_eNgVRqvHtD0zTZsEc6-VV-JvLexhqUzORcxaOzi6-AYWXvTBHm4bjyPjs7Vd8pZGH6SRpkNtoIAiw4"));
        Assert.True(PushEndpoints.IsValidAuthSecret("BTBZMqHH6r4Tts7J_aSIgg"));

        Assert.False(PushEndpoints.IsValidPublicKey("BTBZMqHH6r4Tts7J_aSIgg"));
        Assert.False(PushEndpoints.IsValidAuthSecret("BCVxsr7N_eNgVRqvHtD0zTZsEc6-VV-JvLexhqUzORcxaOzi6-AYWXvTBHm4bjyPjs7Vd8pZGH6SRpkNtoIAiw4"));
        Assert.False(PushEndpoints.IsValidPublicKey("não é base64url"));
        Assert.False(PushEndpoints.IsValidAuthSecret(null));
        Assert.False(PushEndpoints.IsValidPublicKey("ACVxsr7N_eNgVRqvHtD0zTZsEc6-VV-JvLexhqUzORcxaOzi6-AYWXvTBHm4bjyPjs7Vd8pZGH6SRpkNtoIAiw4"));
    }
}
