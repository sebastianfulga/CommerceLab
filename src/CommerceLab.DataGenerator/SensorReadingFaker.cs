using Bogus;
using CommerceLab.Application.Telemetry;

namespace CommerceLab.DataGenerator;

internal static class SensorReadingFaker
{
    private const int DeviceCount = 20;

    private static readonly string[] SensorTypes = ["Door", "Movement", "Temperature", "WallPlug"];

    public static Faker<SensorReading> Create(TimeProvider timeProvider) =>
        new Faker<SensorReading>().CustomInstantiator(faker =>
        {
            string type = faker.PickRandom(SensorTypes);
            double value = type switch
            {
                "Temperature" => Math.Round(faker.Random.Double(15, 30), 1),
                "WallPlug" => Math.Round(faker.Random.Double(0, 2300), 0),
                _ => faker.Random.Int(0, 1),
            };

            return new SensorReading(
                faker.Random.Guid(),
                $"device-{faker.Random.Int(1, DeviceCount):00}",
                type,
                value,
                timeProvider.GetUtcNow().AddSeconds(-faker.Random.Int(0, 3600)));
        });
}
