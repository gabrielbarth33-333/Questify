namespace Questify.Application;

public static class ApplicationMarker
{
    public static IReadOnlyCollection<Type> DependencyMarkers => [typeof(Questify.Domain.DomainMarker)];
}
