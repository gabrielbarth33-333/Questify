namespace Questify.Infrastructure;

public sealed class InfrastructureMarker
{
    public static IReadOnlyCollection<Type> DependencyMarkers =>
        [typeof(Questify.Application.ApplicationMarker), typeof(Questify.Domain.DomainMarker)];
}
