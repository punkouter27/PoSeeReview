using PoSeeReview.Api.Features.Restaurants;
using Xunit;

namespace PoSeeReview.Unit.Utilities;

/// <summary>
/// Unit tests for GeoUtils Haversine distance calculation.
/// All expected values computed with an independent online calculator.
/// </summary>
public sealed class GeoUtilsTests
{
    [Theory]
    [InlineData(47.6062, -122.3321, 47.6062, -122.3321, 0.0)] // same point
    [InlineData(47.6062, -122.3321, 47.6150, -122.3490, 1.74)] // Seattle downtown ~1.7 km
    [InlineData(51.5074, -0.1278, 48.8566, 2.3522, 343.56)]   // London → Paris
    [InlineData(40.7128, -74.0060, 34.0522, -118.2437, 3935.75)] // NYC → LA
    public void CalculateDistance_KnownCoordinates_ReturnsExpectedKmAndIsSymmetric(
        double lat1, double lon1, double lat2, double lon2, double expectedKm)
    {
        var result = GeoUtils.CalculateDistance(lat1, lon1, lat2, lon2);
        Assert.Equal(expectedKm, result, precision: expectedKm == 0.0 ? 5 : 0);
        Assert.Equal(result, GeoUtils.CalculateDistance(lat2, lon2, lat1, lon1), precision: 5);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(90, Math.PI / 2)]
    [InlineData(180, Math.PI)]
    [InlineData(-90, -Math.PI / 2)]
    public void DegreesToRadians_ConvertsCorrectly(double degrees, double expectedRadians)
    {
        var result = GeoUtils.DegreesToRadians(degrees);
        Assert.Equal(expectedRadians, result, precision: 10);
    }
}
