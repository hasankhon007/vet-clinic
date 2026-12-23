namespace VetClinic.Application.Auth;

public interface IAccessTokenIssuer
{
    AccessToken Issue(Guid userId);
}
