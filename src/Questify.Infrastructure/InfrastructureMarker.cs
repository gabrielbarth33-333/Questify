namespace Questify.Infrastructure;

public static class InfrastructureMarker
{
    public static IReadOnlyCollection<Type> DependencyMarkers =>
        [typeof(Questify.Application.ApplicationMarker), typeof(Questify.Domain.DomainMarker)];
}
