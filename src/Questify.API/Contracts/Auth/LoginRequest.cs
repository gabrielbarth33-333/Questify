namespace Questify.API.Contracts.Auth;

public sealed record LoginRequest(
    string EmailOrUsername,
    string Password);
