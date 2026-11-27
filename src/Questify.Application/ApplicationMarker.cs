namespace Questify.Application;

public sealed class ApplicationMarker
{
    public static IReadOnlyCollection<Type> DependencyMarkers => [typeof(Questify.Domain.DomainMarker)];
}
