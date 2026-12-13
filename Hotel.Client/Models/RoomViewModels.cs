using Hotel.Core.Services;

namespace Hotel.Client.Models;

// Query string of the rooms page (GET form, so a search can be shared / bookmarked)
public sealed class RoomSearchForm
{
    public DateTime? Arrivee { get; set; }
    public DateTime? Depart { get; set; }
    public int Personnes { get; set; } = 1;
    public int? TypeId { get; set; }
    public decimal? PrixMax { get; set; }
    public int? CapaciteMin { get; set; }
    public string? Tri { get; set; }
    public int Page { get; set; } = 1;
}

public sealed class RoomsPageViewModel
{
    public RoomSearchForm Form { get; set; } = new();
    public List<RoomTypeOption> Types { get; set; } = [];
    public PagedResult<AvailableRoom>? Result { get; set; }
    public string? Error { get; set; }

    public bool Searched => Result is not null;

    // Values of the current search, for links (pagination, details, booking)
    public Dictionary<string, string> RouteValues(int? page = null)
    {
        var values = new Dictionary<string, string>();
        if (Form.Arrivee is { } a) values["arrivee"] = a.ToString("yyyy-MM-dd");
        if (Form.Depart is { } d) values["depart"] = d.ToString("yyyy-MM-dd");
        values["personnes"] = Form.Personnes.ToString();
        if (Form.TypeId is { } t) values["typeId"] = t.ToString();
        if (Form.PrixMax is { } p) values["prixMax"] = p.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (Form.CapaciteMin is { } c) values["capaciteMin"] = c.ToString();
        if (!string.IsNullOrEmpty(Form.Tri)) values["tri"] = Form.Tri;
        values["page"] = (page ?? Form.Page).ToString();
        return values;
    }
}

public sealed class RoomTypePageViewModel
{
    public RoomTypeDetails Type { get; set; } = null!;
    public DateTime? Arrivee { get; set; }
    public DateTime? Depart { get; set; }
    public int Personnes { get; set; } = 1;
}
