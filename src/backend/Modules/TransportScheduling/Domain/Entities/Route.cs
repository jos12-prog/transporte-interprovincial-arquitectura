namespace TransportPlatform.Modules.TransportScheduling.Domain.Entities;

public sealed class Route
{
    public Guid Id { get; private set; }
    public Guid CompanyId { get; private set; }
    public string OriginCity { get; private set; } = string.Empty;
    public string DestinationCity { get; private set; } = string.Empty;
    public string OriginKey { get; private set; } = string.Empty;
    public string DestinationKey { get; private set; } = string.Empty;
    public bool IsActive { get; private set; } = true;

    private Route()
    {
    }

    public Route(Guid id, Guid companyId, string originCity, string destinationCity)
    {
        if (id == Guid.Empty || companyId == Guid.Empty)
        {
            throw new ArgumentException("Route and company ids are required.", nameof(id));
        }

        Id = id;
        CompanyId = companyId;
        OriginCity = CityNameNormalizer.NormalizeDisplay(originCity);
        DestinationCity = CityNameNormalizer.NormalizeDisplay(destinationCity);
        OriginKey = CityNameNormalizer.ComparisonKey(OriginCity);
        DestinationKey = CityNameNormalizer.ComparisonKey(DestinationCity);

        if (OriginKey == DestinationKey)
        {
            throw new ArgumentException("Origin and destination must be different.", nameof(destinationCity));
        }
    }

    public void Update(string originCity, string destinationCity)
    {
        var origin = CityNameNormalizer.NormalizeDisplay(originCity);
        var destination = CityNameNormalizer.NormalizeDisplay(destinationCity);
        if (CityNameNormalizer.ComparisonKey(origin) == CityNameNormalizer.ComparisonKey(destination))
        {
            throw new ArgumentException("Origin and destination must be different.", nameof(destinationCity));
        }

        OriginCity = origin;
        DestinationCity = destination;
        OriginKey = CityNameNormalizer.ComparisonKey(origin);
        DestinationKey = CityNameNormalizer.ComparisonKey(destination);
    }

    public void SetActive(bool isActive) => IsActive = isActive;

    internal static string RequiredText(string value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("A non-empty value is required.", parameterName);
        }

        return value.Trim();
    }
}
