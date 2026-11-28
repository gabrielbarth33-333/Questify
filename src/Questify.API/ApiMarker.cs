namespace Questify.API;

public static class ApiMarker
{
    public static IReadOnlyCollection<Type> DependencyMarkers =>
        [typeof(Questify.Application.ApplicationMarker), typeof(Questify.Infrastructure.InfrastructureMarker)];
}
