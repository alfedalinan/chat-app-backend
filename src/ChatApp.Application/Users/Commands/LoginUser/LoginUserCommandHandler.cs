using ChatApp.Application.Common.Exceptions;
using ChatApp.Application.Common.Interfaces;
using ChatApp.Domain.Users;
using MediatR;

namespace ChatApp.Application.Users.Commands.LoginUser;

public class LoginUserCommandHandler : IRequestHandler<LoginUserCommand, LoginUserResult>
{
    private readonly IUserRepository _userRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IJwtTokenGenerator _jwtTokenGenerator;

    public LoginUserCommandHandler(
        IUserRepository userRepository, 
        IPasswordHasher passwordHasher,
        IJwtTokenGenerator jwtTokenGenerator)
    {
        _userRepository = userRepository;
        _passwordHasher = passwordHasher;
        _jwtTokenGenerator = jwtTokenGenerator;
    }

    public async Task<LoginUserResult> Handle(LoginUserCommand request, CancellationToken cancellationToken)
    {
        User? user = null;
        if (request.UsernameOrEmail.Contains('@'))
        {
            user = await _userRepository.GetByEmailAsync(request.UsernameOrEmail, cancellationToken);
        }
        else
        {
            user = await _userRepository.GetByUsernameAsync(request.UsernameOrEmail, cancellationToken);
            if (user == null)
            {
                user = await _userRepository.GetByEmailAsync(request.UsernameOrEmail, cancellationToken);
            }
        }

        if (user == null)
        {
            throw new UnauthorizedException("Invalid credentials.", "INVALID_CREDENTIALS");
        }

        var isPasswordValid = _passwordHasher.VerifyPassword(request.Password, user.PasswordHash);
        if (!isPasswordValid)
        {
            throw new UnauthorizedException("Invalid credentials.", "INVALID_CREDENTIALS");
        }

        var token = _jwtTokenGenerator.GenerateToken(user);

        return new LoginUserResult(user.Id, user.Username, user.Email, user.CreatedAt, token);
    }
}
