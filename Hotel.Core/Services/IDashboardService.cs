using Hotel.Core.Enums;

namespace Hotel.Core.Services;

// Occupancy and revenue figures for the back-office dashboard.
// Periods are given as dates with "to" INCLUDED (from 01/12 to 31/12 = 31 nights).
// A room is occupied on night D when a reservation that is not cancelled has DateArrivee <= D < DateDepart
// (same rule as availability). Only active rooms are counted.
public interface IDashboardService
{
    // Throws ArgumentException when to < from or the period is longer than MaxPeriodDays.
    Task<OccupancyReport> GetOccupancyAsync(DateTime from, DateTime to);

    Task<RevenueReport> GetRevenueAsync(DateTime from, DateTime to);
}

public static class DashboardLimits
{
    public const int MaxPeriodDays = 366;
}

public sealed record OccupancyDay(DateTime Date, int Occupied, int ActiveRooms)
{
    public double Rate => ActiveRooms == 0 ? 0 : Occupied * 100d / ActiveRooms;
}

public sealed record OccupancyByType(string Type, int Rooms, int NightsBooked, int NightsAvailable)
{
    public double Rate => NightsAvailable == 0 ? 0 : NightsBooked * 100d / NightsAvailable;
}

public sealed class OccupancyReport
{
    public DateTime From { get; init; }
    public DateTime To { get; init; }
    public int ActiveRooms { get; init; }

    // Today (independent of the period)
    public int OccupiedToday { get; init; }
    public int ArrivalsToday { get; init; }
    public int DeparturesToday { get; init; }
    public double RateToday => ActiveRooms == 0 ? 0 : OccupiedToday * 100d / ActiveRooms;

    // Period
    public int NightsBooked { get; init; }
    public int NightsAvailable { get; init; }
    public double Rate => NightsAvailable == 0 ? 0 : NightsBooked * 100d / NightsAvailable;
    public List<OccupancyDay> Days { get; init; } = [];
    public List<OccupancyByType> ByType { get; init; } = [];
}

public sealed record RevenueByMonth(int Year, int Month, decimal Collected, decimal Refunded)
{
    public DateTime MonthStart => new(Year, Month, 1);
}

public sealed record RevenueByMode(ModePaiement Mode, int Payments, decimal Amount);

public sealed record RevenueByType(string Type, int Nights, decimal Amount)
{
    public decimal AverageRate => Nights == 0 ? 0 : Amount / Nights;
}

public sealed class RevenueReport
{
    public DateTime From { get; init; }
    public DateTime To { get; init; }

    // Payments made in the period (by DatePaiement)
    public decimal Collected { get; init; }  // Valide
    public decimal Pending { get; init; }    // EnAttente
    public decimal Refunded { get; init; }   // Rembourse
    public List<RevenueByMonth> ByMonth { get; init; } = [];
    public List<RevenueByMode> ByMode { get; init; } = [];

    // Room revenue of the nights inside the period (PrixParNuit of each booked night, not cancelled)
    public decimal RoomRevenue { get; init; }
    public int NightsBooked { get; init; }
    public int NightsAvailable { get; init; }
    public decimal AverageDailyRate => NightsBooked == 0 ? 0 : RoomRevenue / NightsBooked;        // ADR
    public decimal RevenuePerAvailableRoom => NightsAvailable == 0 ? 0 : RoomRevenue / NightsAvailable; // RevPAR
    public List<RevenueByType> ByType { get; init; } = [];

    // Not cancelled reservations of the period (arrival inside the period) that are not fully paid
    public decimal Outstanding { get; init; }
    public int UnpaidReservations { get; init; }
}
