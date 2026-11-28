using Questify.Application.DTOs;
using Questify.Domain.Entities;

namespace Questify.Application.Abstractions;

public interface ITokenService
{
    TokenResult CreateToken(User user);
}
