// ============================================================
//  Blood Bank Management System
//  SINGLE-FILE ASP.NET CORE APP (C# is the only language used)
//  Run:  dotnet run   ->  open the printed localhost URL
//  Data is saved to bloodbank_data.json next to the exe.
// ============================================================
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

var store = Store.Load();

// ---------- ROUTES ----------
app.MapGet("/", () => Html(Home(store)));

app.MapGet("/donors", (string? q, string? msg) => Html(Donors(store, q, msg)));
app.MapPost("/donors/add", async (HttpContext ctx) =>
{
    var f = await ctx.Request.ReadFormAsync();
    store.Donors.Add(new Donor
    {
        Id = store.Next(),
        Name = Str(f["name"]), Age = Int(f["age"]), Gender = Str(f["gender"]),
        BloodGroup = Str(f["bloodGroup"]), Phone = Str(f["phone"]),
        Email = Str(f["email"]), Address = Str(f["address"])
    });
    store.Save();
    return Results.Redirect("/donors?msg=" + Uri.EscapeDataString($"Donor {Str(f["name"])} registered."));
});
app.MapPost("/donors/delete", async (HttpContext ctx) =>
{
    var f = await ctx.Request.ReadFormAsync();
    int id = Int(f["id"]);
    var d = store.Donors.FirstOrDefault(x => x.Id == id);
    if (d != null)
    {
        if (store.Donations.Any(x => x.DonorId == id))
            return Results.Redirect("/donors?msg=" + Uri.EscapeDataString("Cannot delete: donor has donation records."));
        store.Donors.Remove(d);
        store.Save();
    }
    return Results.Redirect("/donors");
});

app.MapGet("/patients", (string? q, string? msg) => Html(Patients(store, q, msg)));
app.MapPost("/patients/add", async (HttpContext ctx) =>
{
    var f = await ctx.Request.ReadFormAsync();
    store.Patients.Add(new Patient
    {
        Id = store.Next(),
        Name = Str(f["name"]), Age = Int(f["age"]), Gender = Str(f["gender"]),
        BloodGroup = Str(f["bloodGroup"]), Phone = Str(f["phone"]),
        Hospital = Str(f["hospital"]), Reason = Str(f["reason"])
    });
    store.Save();
    return Results.Redirect("/patients?msg=" + Uri.EscapeDataString($"Patient {Str(f["name"])} registered."));
});
app.MapPost("/patients/delete", async (HttpContext ctx) =>
{
    var f = await ctx.Request.ReadFormAsync();
    int id = Int(f["id"]);
    var p = store.Patients.FirstOrDefault(x => x.Id == id);
    if (p != null)
    {
        if (store.Requests.Any(r => r.PatientId == id && r.Status == "Pending"))
            return Results.Redirect("/patients?msg=" + Uri.EscapeDataString("Cannot delete: patient has a pending request."));
        store.Patients.Remove(p);
        store.Save();
    }
    return Results.Redirect("/patients");
});

app.MapGet("/donations", (string? msg) => Html(Donations(store, msg)));
app.MapPost("/donations/add", async (HttpContext ctx) =>
{
    var f = await ctx.Request.ReadFormAsync();
    var donor = store.Donors.FirstOrDefault(d => d.Id == Int(f["donorId"]));
    if (donor == null)
        return Results.Redirect("/donations?msg=" + Uri.EscapeDataString("Please select a valid donor."));
    store.Donations.Add(new Donation
    {
        Id = store.Next(), DonorId = donor.Id, BloodGroup = donor.BloodGroup,
        Date = Str(f["date"]), Units = Int(f["units"]), Volume = Int(f["volume"]), Place = Str(f["place"])
    });
    store.Save();
    return Results.Redirect("/donations?msg=" + Uri.EscapeDataString($"Donation recorded - {donor.BloodGroup} added to stock."));
});
app.MapPost("/donations/delete", async (HttpContext ctx) =>
{
    var f = await ctx.Request.ReadFormAsync();
    var d = store.Donations.FirstOrDefault(x => x.Id == Int(f["id"]));
    if (d != null) { store.Donations.Remove(d); store.Save(); }
    return Results.Redirect("/donations?msg=" + Uri.EscapeDataString("Donation deleted, stock updated."));
});

app.MapGet("/requests", (string? group, string? msg) => Html(Requests(store, group, msg)));
app.MapPost("/requests/add", async (HttpContext ctx) =>
{
    var f = await ctx.Request.ReadFormAsync();
    var patient = store.Patients.FirstOrDefault(p => p.Id == Int(f["patientId"]));
    if (patient == null)
        return Results.Redirect("/requests?msg=" + Uri.EscapeDataString("Please select a valid patient."));
    store.Requests.Add(new BloodRequest
    {
        Id = store.Next(), PatientId = patient.Id, BloodGroup = patient.BloodGroup,
        Units = Int(f["units"]), RequiredBy = Str(f["requiredBy"]), Urgency = Str(f["urgency"]),
        RequestedBy = Str(f["requestedBy"]), Remarks = Str(f["remarks"]),
        Status = "Pending", ActionDate = ""
    });
    store.Save();
    return Results.Redirect("/requests?msg=" + Uri.EscapeDataString($"Request submitted for {patient.Name} ({patient.BloodGroup})."));
});
app.MapPost("/requests/approve", async (HttpContext ctx) =>
{
    var f = await ctx.Request.ReadFormAsync();
    var r = store.Requests.FirstOrDefault(x => x.Id == Int(f["id"]));
    if (r != null && r.Status == "Pending")
    {
        int available = store.Stock().TryGetValue(r.BloodGroup, out var u) ? u : 0;
        if (available < r.Units)
            return Results.Redirect("/requests?msg=" + Uri.EscapeDataString($"Not enough stock: only {available}U of {r.BloodGroup}."));
        r.Status = "Approved";
        r.ActionDate = DateTime.Today.ToString("yyyy-MM-dd");
        store.Save();
        return Results.Redirect("/requests?msg=" + Uri.EscapeDataString($"Request #{r.Id} approved - {r.Units}U deducted."));
    }
    return Results.Redirect("/requests");
});
app.MapPost("/requests/reject", async (HttpContext ctx) =>
{
    var f = await ctx.Request.ReadFormAsync();
    var r = store.Requests.FirstOrDefault(x => x.Id == Int(f["id"]));
    if (r != null && r.Status == "Pending")
    {
        r.Status = "Rejected";
        r.ActionDate = DateTime.Today.ToString("yyyy-MM-dd");
        store.Save();
    }
    return Results.Redirect("/requests?msg=" + Uri.EscapeDataString($"Request rejected."));
});

app.MapGet("/history", (string? status, string? q, string? msg) => Html(History(store, status, q, msg)));
app.MapPost("/history/complete", async (HttpContext ctx) =>
{
    var f = await ctx.Request.ReadFormAsync();
    var r = store.Requests.FirstOrDefault(x => x.Id == Int(f["id"]));
    if (r != null && r.Status == "Approved")
    {
        r.Status = "Completed";
        r.ActionDate = DateTime.Today.ToString("yyyy-MM-dd");
        store.Save();
    }
    return Results.Redirect("/history?msg=" + Uri.EscapeDataString($"Request marked completed."));
});
app.MapPost("/history/cancel", async (HttpContext ctx) =>
{
    var f = await ctx.Request.ReadFormAsync();
    var r = store.Requests.FirstOrDefault(x => x.Id == Int(f["id"]));
    if (r != null && r.Status == "Approved")
    {
        r.Status = "Pending";
        r.ActionDate = "";
        store.Save();
    }
    return Results.Redirect("/history?msg=" + Uri.EscapeDataString("Approved request cancelled, stock restored."));
});

app.MapGet("/stock", () => Html(Stock(store)));

app.Run();

// ============================================================
//  HELPERS  (all C#)
// ============================================================
static IResult Html(string full) => Results.Content(full, "text/html; charset=utf-8;");
static string Str(string? v) => WebUtility.HtmlDecode(v ?? "").Trim();
static int Int(string? v) => int.TryParse((v ?? "").Trim(), out var n) ? n : 0;
static string E(object? v) => WebUtility.HtmlEncode(v?.ToString() ?? "");
static string Today() => DateTime.Today.ToString("yyyy-MM-dd");

static string Pill(string g) => $"<span class='group-pill'>{E(g)}</span>";
static string Badge(string status) => $"<span class='badge badge-{E(status.ToLower())}'>{E(status)}</span>";
static string UrgencyBadge(string u) =>
    $"<span class='badge badge-{E(u == "Normal" ? "pending" : u.ToLower())}'>{E(u)}</span>";

static string Layout(string title, string active, string body, string? toast = null)
{
    var nav = new (string Label, string Href, string Key)[]
    {
        ("Home", "/", "home"), ("Donor", "/donors", "donors"), ("Patient", "/patients", "patients"),
        ("Donation", "/donations", "donations"), ("Blood Request", "/requests", "requests"),
        ("Request History", "/history", "history"), ("Blood Stock", "/stock", "stock")
    };
    var links = new StringBuilder();
    foreach (var n in nav)
        links.Append($"<li><a class='nav-link{(n.Key == active ? " active" : "")}' href='{n.Href}'>{n.Label}</a></li>");

    var sb = new StringBuilder();
    sb.Append("<!DOCTYPE html><html lang='en'><head><meta charset='utf-8'/>");
    sb.Append("<meta name='viewport' content='width=device-width, initial-scale=1.0'/>");
    sb.Append($"<title>{E(title)} - Blood Bank Management System</title>");
    sb.Append("<link href='https://fonts.googleapis.com/css2?family=Montserrat:wght@400;500;600;700;800&display=swap' rel='stylesheet'/>");
    sb.Append("<style>").Append(Styles.Css).Append("</style></head><body>");
    sb.Append("<nav class='navbar'><div class='nav-container'>");
    sb.Append("<a href='/' class='nav-logo'>Blood Bank Management System <span class='logo-drop'>&#9679;</span></a>");
    sb.Append("<ul class='nav-menu'>").Append(links).Append("</ul></div></nav>");
    if (!string.IsNullOrEmpty(toast)) sb.Append($"<div class='toast show'>{E(toast)}</div>");
    sb.Append("<main>").Append(body).Append("</main>");
    sb.Append("<footer class='footer'>Blood Bank Management System - single-file C# / ASP.NET Core</footer>");
    sb.Append("</body></html>");
    return sb.ToString();
}

// ---------- PAGES ----------
static string Home(Store s)
{
    var stock = s.Stock();
    int totalUnits = stock.Values.Sum();
    var critical = stock.Where(kv => kv.Value < Store.CriticalLimit).OrderBy(kv => kv.Value).ToList();
    var recent = s.Requests.OrderByDescending(r => r.Id).Take(5).ToList();

    var body = new StringBuilder();
    body.Append("""
        <section class='page'><div class='hero-banner'>
          <h1>Save Blood,<span> Save Lives</span></h1>
          <p>Blood Bank Management System - a complete application built in C#. Register donors &amp; patients,
          record donations, handle blood requests and track stock in real time.</p>
          <div class='hero-buttons'><a class='btn btn-primary' href='/donors'>Become a Donor</a>
          <a class='btn btn-secondary' href='/requests'>Request Blood</a></div>
        </div><div class='container'>
        """);
    body.Append("<h2 class='section-title'>Dashboard <span>Overview</span></h2>");
    body.Append("<p class='section-subtitle'>Live summary of your blood bank</p><div class='stats-grid'>");
    body.Append(Stat("&#129656;", s.Donors.Count, "Registered Donors"));
    body.Append(Stat("&#129658;", s.Patients.Count, "Registered Patients"));
    body.Append(Stat("&#129397;", s.Donations.Count, "Total Donations"));
    body.Append(Stat("&#128203;", s.Requests.Count, "Blood Requests"));
    body.Append(Stat("&#128657;", totalUnits, "Units in Stock"));
    body.Append(Stat("&#9888;&#65039;", critical.Count, "Critical Blood Groups", true));
    body.Append("</div>");

    body.Append("<div class='home-columns'><div class='panel'><h3>&#128293; Critical Stock Alert</h3>");
    body.Append(critical.Count == 0
        ? "<p class='empty-note'>All blood groups are sufficiently stocked.</p>"
        : string.Join("", critical.Select(kv => $"<div class='alert-row'>{Pill(kv.Key)}<strong>{kv.Value} unit(s) available</strong></div>")));
    body.Append("</div><div class='panel'><h3>&#128337; Recent Requests</h3>");
    if (recent.Count == 0) body.Append("<p class='empty-note'>No requests yet.</p>");
    foreach (var r in recent)
    {
        var name = s.Patients.FirstOrDefault(p => p.Id == r.PatientId)?.Name ?? "-";
        body.Append($"<div class='mini-row'><span>{E(name)} ({E(r.BloodGroup)}) &middot; {r.Units}U</span>{Badge(r.Status)}</div>");
    }
    body.Append("</div></div>");

    body.Append("""
        <div class='panel'><h3>&#128214; How It Works</h3><div class='steps'>
        <div class='step'><span class='step-num'>1</span><h4>Register</h4><p>Donors &amp; patients register with their details and blood group.</p></div>
        <div class='step'><span class='step-num'>2</span><h4>Donate</h4><p>Record every donation - stock updates automatically.</p></div>
        <div class='step'><span class='step-num'>3</span><h4>Request</h4><p>Patients raise blood requests specifying units needed.</p></div>
        <div class='step'><span class='step-num'>4</span><h4>Fulfil &amp; Track</h4><p>Approve or reject requests and review full history.</p></div>
        </div></div></div></section>
        """);
    return Layout("Home", "home", body.ToString());
}

static string Stat(string icon, int value, string label, bool danger = false)
    => $"<div class='stat-card{(danger ? " stat-danger" : "")}'><div class='stat-icon'>{icon}</div><div class='stat-info'><h3>{value}</h3><p>{E(label)}</p></div></div>";

static string GroupOptions(string selected = "")
    => string.Join("", Store.Groups.Select(g => $"<option value='{g}'{(g == selected ? " selected" : "")}>{g}</option>"));
static string GenderOptions(string selected = "")
    => string.Join("", new[] { "Male", "Female", "Other" }.Select(g => $"<option value='{g}'{(g == selected ? " selected" : "")}>{g}</option>"));

static string Donors(Store s, string? q, string? msg)
{
    IEnumerable<Donor> list = s.Donors.OrderBy(d => d.Name);
    if (!string.IsNullOrWhiteSpace(q))
    {
        var sq = q.Trim().ToLower();
        list = list.Where(d => d.Name.ToLower().Contains(sq) || d.Phone.Contains(sq) || d.BloodGroup.ToLower().Contains(sq));
    }
    var rows = list.ToList();

    var body = new StringBuilder();
    body.Append("<section class='page'><div class='container'>");
    body.Append("<h2 class='section-title'>Donor <span>Registration</span></h2><p class='section-subtitle'>Register donors and manage the donor directory</p>");
    body.Append("""
        <div class='form-panel'><h3>Add New Donor</h3><form method='post' action='/donors/add'><div class='form-grid'>
        <div class='form-group'><label>Full Name *</label><input name='name' required placeholder='e.g. Rahul Sharma'/></div>
        <div class='form-group'><label>Age *</label><input name='age' type='number' min='18' max='65' required/></div>
        <div class='form-group'><label>Gender *</label><select name='gender' required><option value=''>Select</option>
        """);
    body.Append(GenderOptions());
    body.Append("</select></div><div class='form-group'><label>Blood Group *</label><select name='bloodGroup' required>");
    body.Append(GroupOptions());
    body.Append("""
        </select></div>
        <div class='form-group'><label>Phone *</label><input name='phone' required pattern="[0-9]{10}" placeholder='10-digit number'/></div>
        <div class='form-group'><label>Email</label><input name='email' type='email' placeholder='name@mail.com'/></div>
        <div class='form-group full'><label>Address</label><input name='address' placeholder='City, State'/></div>
        </div><button type='submit' class='btn btn-primary'>Register Donor</button></form></div>
        """);
    body.Append("<div class='table-panel'><div class='table-head'><h3>Donor List (").Append(rows.Count).Append(")</h3>");
    body.Append("<form method='get' action='/donors' class='filter-row'><input type='search' name='q' class='search-box' placeholder='Search name / phone / group...'/>");
    body.Append("<button class='btn btn-sm btn-link'>Search</button></form></div>");
    body.Append("<div class='table-wrap'><table><thead><tr><th>ID</th><th>Name</th><th>Age</th><th>Gender</th><th>Blood Group</th><th>Phone</th><th>Email</th><th>Address</th><th>Action</th></tr></thead><tbody>");
    if (rows.Count == 0) body.Append("<tr><td colspan='9' class='empty-note'>No donors found.</td></tr>");
    foreach (var d in rows)
    {
        body.Append($"<tr><td>#{d.Id}</td><td>{E(d.Name)}</td><td>{d.Age}</td><td>{E(d.Gender)}</td><td>{Pill(d.BloodGroup)}</td><td>{E(d.Phone)}</td><td>{E(d.Email)}</td><td>{E(d.Address)}</td>");
        body.Append($"<td><form method='post' action='/donors/delete' class='inline-form'><input type='hidden' name='id' value='{d.Id}'/><button class='btn btn-sm btn-danger'>Delete</button></form></td></tr>");
    }
    body.Append("</tbody></table></div></div></div></section>");
    return Layout("Donors", "donors", body.ToString(), msg);
}

static string Patients(Store s, string? q, string? msg)
{
    IEnumerable<Patient> list = s.Patients.OrderBy(p => p.Name);
    if (!string.IsNullOrWhiteSpace(q))
    {
        var sq = q.Trim().ToLower();
        list = list.Where(p => p.Name.ToLower().Contains(sq) || p.Phone.Contains(sq) || p.BloodGroup.ToLower().Contains(sq));
    }
    var rows = list.ToList();

    var body = new StringBuilder();
    body.Append("<section class='page'><div class='container'>");
    body.Append("<h2 class='section-title'>Patient <span>Registration</span></h2><p class='section-subtitle'>Register patients who may need blood</p>");
    body.Append("""
        <div class='form-panel'><h3>Add New Patient</h3><form method='post' action='/patients/add'><div class='form-grid'>
        <div class='form-group'><label>Full Name *</label><input name='name' required placeholder='e.g. Priya Verma'/></div>
        <div class='form-group'><label>Age *</label><input name='age' type='number' min='0' max='120' required/></div>
        <div class='form-group'><label>Gender *</label><select name='gender' required><option value=''>Select</option>
        """);
    body.Append(GenderOptions());
    body.Append("</select></div><div class='form-group'><label>Blood Group *</label><select name='bloodGroup' required>");
    body.Append(GroupOptions());
    body.Append("""
        </select></div>
        <div class='form-group'><label>Phone *</label><input name='phone' required pattern="[0-9]{10}" placeholder='10-digit number'/></div>
        <div class='form-group'><label>Hospital / Ward</label><input name='hospital' placeholder='e.g. City Hospital, Ward B'/></div>
        <div class='form-group full'><label>Reason / Diagnosis</label><input name='reason' placeholder='e.g. Surgery, Anemia, Accident'/></div>
        </div><button type='submit' class='btn btn-primary'>Register Patient</button></form></div>
        """);
    body.Append("<div class='table-panel'><div class='table-head'><h3>Patient List (").Append(rows.Count).Append(")</h3>");
    body.Append("<form method='get' action='/patients' class='filter-row'><input type='search' name='q' class='search-box' placeholder='Search name / phone / group...'/>");
    body.Append("<button class='btn btn-sm btn-link'>Search</button></form></div>");
    body.Append("<div class='table-wrap'><table><thead><tr><th>ID</th><th>Name</th><th>Age</th><th>Gender</th><th>Blood Group</th><th>Phone</th><th>Hospital</th><th>Reason</th><th>Action</th></tr></thead><tbody>");
    if (rows.Count == 0) body.Append("<tr><td colspan='9' class='empty-note'>No patients found.</td></tr>");
    foreach (var p in rows)
    {
        body.Append($"<tr><td>#{p.Id}</td><td>{E(p.Name)}</td><td>{p.Age}</td><td>{E(p.Gender)}</td><td>{Pill(p.BloodGroup)}</td><td>{E(p.Phone)}</td><td>{E(p.Hospital)}</td><td>{E(p.Reason)}</td>");
        body.Append($"<td><form method='post' action='/patients/delete' class='inline-form'><input type='hidden' name='id' value='{p.Id}'/><button class='btn btn-sm btn-danger'>Delete</button></form></td></tr>");
    }
    body.Append("</tbody></table></div></div></div></section>");
    return Layout("Patients", "patients", body.ToString(), msg);
}

static string Donations(Store s, string? msg)
{
    var donorOpts = s.Donors.Count == 0
        ? "<option value='0'>No donors - register a donor first</option>"
        : string.Join("", s.Donors.OrderBy(d => d.Name)
            .Select(d => $"<option value='{d.Id}'>{E(d.Name)} ({E(d.BloodGroup)}) #{d.Id}</option>"));

    var body = new StringBuilder();
    body.Append("<section class='page'><div class='container'>");
    body.Append("<h2 class='section-title'>Blood <span>Donation</span></h2><p class='section-subtitle'>Record donations - stock increases automatically</p>");
    body.Append("""
        <div class='form-panel'><h3>Record New Donation</h3><form method='post' action='/donations/add'><div class='form-grid'>
        <div class='form-group'><label>Select Donor *</label><select name='donorId' required>
        """);
    body.Append(donorOpts);
    body.Append($"""
        </select></div>
        <div class='form-group'><label>Donation Date *</label><input name='date' type='date' value='{Today()}' required/></div>
        <div class='form-group'><label>Units (U) *</label><input name='units' type='number' min='1' max='2' value='1' required/></div>
        <div class='form-group'><label>Quantity (ml) *</label><select name='volume'><option value='450'>450 ml (Standard)</option><option value='350'>350 ml</option><option value='200'>200 ml</option></select></div>
        <div class='form-group'><label>Place / Camp</label><input name='place' placeholder='e.g. Main Blood Bank'/></div>
        </div><button type='submit' class='btn btn-primary'>Save Donation</button></form></div>
        """);
    body.Append("<div class='table-panel'><div class='table-head'><h3>Donation Records (").Append(s.Donations.Count).Append(")</h3></div>");
    body.Append("<div class='table-wrap'><table><thead><tr><th>ID</th><th>Donor</th><th>Blood Group</th><th>Date</th><th>Units</th><th>Volume</th><th>Place</th><th>Action</th></tr></thead><tbody>");
    if (s.Donations.Count == 0) body.Append("<tr><td colspan='8' class='empty-note'>No donations recorded yet.</td></tr>");
    foreach (var d in s.Donations.OrderByDescending(x => x.Id))
    {
        var name = s.Donors.FirstOrDefault(x => x.Id == d.DonorId)?.Name ?? "-";
        body.Append($"<tr><td>#{d.Id}</td><td>{E(name)}</td><td>{Pill(d.BloodGroup)}</td><td>{E(d.Date)}</td><td>{d.Units}</td><td>{d.Volume} ml</td><td>{E(d.Place)}</td>");
        body.Append($"<td><form method='post' action='/donations/delete' class='inline-form'><input type='hidden' name='id' value='{d.Id}'/><button class='btn btn-sm btn-danger'>Delete</button></form></td></tr>");
    }
    body.Append("</tbody></table></div></div></div></section>");
    return Layout("Donations", "donations", body.ToString(), msg);
}

static string Requests(Store s, string? group, string? msg)
{
    var stock = s.Stock();
    var pending = s.Requests.Where(r => r.Status == "Pending").OrderByDescending(r => r.Id).ToList();
    var patientOpts = s.Patients.Count == 0
        ? "<option value='0'>No patients - register a patient first</option>"
        : string.Join("", s.Patients.OrderBy(p => p.Name)
            .Select(p => $"<option value='{p.Id}'>{E(p.Name)} ({E(p.BloodGroup)}) #{p.Id}</option>"));

    var body = new StringBuilder();
    body.Append("<section class='page'><div class='container'>");
    body.Append("<h2 class='section-title'>Blood <span>Request</span></h2><p class='section-subtitle'>Raise a request for a patient and check availability first</p>");

    string selectedGroup = group ?? "O+";
    int availableUnits = stock.TryGetValue(selectedGroup, out var units) ? units : 0;
    string availabilityClass = availableUnits > 0 ? "ok" : "fail";
    body.Append("<div class='panel availability-box'><h3>&#128269; Check Availability</h3><form method='get' action='/requests' class='avail-row'><select name='group' onchange='this.form.submit()'>");
    body.Append(GroupOptions(selectedGroup));
    body.Append($"</select><button type='submit' class='btn btn-link'>Check</button><span class='avail-result {availabilityClass}'>{E(selectedGroup)} : {availableUnits} unit(s) available</span></form></div>");

    body.Append("""
        <div class='form-panel'><h3>New Blood Request</h3><form method='post' action='/requests/add'><div class='form-grid'>
        <div class='form-group'><label>Select Patient *</label><select name='patientId' required>
        """);
    body.Append(patientOpts);
    body.Append($"""
        </select></div>
        <div class='form-group'><label>Units Required *</label><input name='units' type='number' min='1' max='10' value='1' required/></div>
        <div class='form-group'><label>Required By *</label><input name='requiredBy' type='date' value='{Today()}' required/></div>
        <div class='form-group'><label>Urgency *</label><select name='urgency' required><option>Normal</option><option>Urgent</option><option>Critical</option></select></div>
        <div class='form-group'><label>Requested By</label><input name='requestedBy' placeholder='Doctor / Hospital name'/></div>
        <div class='form-group full'><label>Remarks</label><input name='remarks' placeholder='Additional notes'/></div>
        </div><button type='submit' class='btn btn-primary'>Submit Request</button></form></div>
        """);

    body.Append("<div class='table-panel'><div class='table-head'><h3>Pending Requests (").Append(pending.Count).Append(")</h3></div>");
    body.Append("<div class='table-wrap'><table><thead><tr><th>ID</th><th>Patient</th><th>Blood Group</th><th>Units</th><th>Required By</th><th>Urgency</th><th>Requested By</th><th>Status</th><th>Action</th></tr></thead><tbody>");
    if (pending.Count == 0) body.Append("<tr><td colspan='9' class='empty-note'>No pending requests.</td></tr>");
    foreach (var r in pending)
    {
        var name = s.Patients.FirstOrDefault(p => p.Id == r.PatientId)?.Name ?? "-";
        int available = stock.TryGetValue(r.BloodGroup, out var u) ? u : 0;
        bool canApprove = available >= r.Units;
        string actions = $"<form method='post' action='/requests/approve' class='inline-form'><input type='hidden' name='id' value='{r.Id}'/><button class='btn btn-sm btn-green'>Approve</button></form> ";
        if (!canApprove) actions += $"<span class='empty-note'>Stock: {available}U</span> ";
        actions += $"<form method='post' action='/requests/reject' class='inline-form'><input type='hidden' name='id' value='{r.Id}'/><button class='btn btn-sm {(canApprove ? "btn-orange" : "btn-gray")}'>{(canApprove ? "Reject" : $"Reject (stock: {available}U)")}</button></form>";
        body.Append($"<tr><td>#{r.Id}</td><td>{E(name)}</td><td>{Pill(r.BloodGroup)}</td><td>{r.Units}</td><td>{E(r.RequiredBy)}</td><td>{UrgencyBadge(r.Urgency)}</td><td>{E(r.RequestedBy)}</td><td>{Badge("Pending")}</td><td>{actions}</td></tr>");
    }
    body.Append("</tbody></table></div></div></div></section>");
    return Layout("Blood Request", "requests", body.ToString(), msg);
}

static string History(Store s, string? status, string? q, string? msg)
{
    var stock = s.Stock();
    var list = s.Requests.OrderByDescending(r => r.Id).AsEnumerable();
    if (!string.IsNullOrWhiteSpace(status)) list = list.Where(r => r.Status == status);
    if (!string.IsNullOrWhiteSpace(q))
    {
        var sq = q.Trim().ToLower();
        list = list.Where(r => r.BloodGroup.ToLower().Contains(sq)
            || (s.Patients.FirstOrDefault(p => p.Id == r.PatientId)?.Name ?? "").ToLower().Contains(sq));
    }
    var rows = list.ToList();

    var body = new StringBuilder();
    body.Append("<section class='page'><div class='container'>");
    body.Append("<h2 class='section-title'>Request <span>History</span></h2><p class='section-subtitle'>Complete record of all blood requests</p>");
    body.Append("<div class='table-panel'><div class='table-head'><h3>All Requests (").Append(rows.Count).Append(")</h3>");
    body.Append("<form method='get' action='/history' class='filter-row'><select name='status'><option value=''>All Status</option>");
    foreach (var st in new[] { "Pending", "Approved", "Rejected", "Completed" })
        body.Append($"<option value='{st}'{(st == status ? " selected" : "")}>{st}</option>");
    body.Append($"</select><input type='search' name='q' value='{E(q)}' class='search-box' placeholder='Search patient / group...'/>");
    body.Append("<button class='btn btn-sm btn-link'>Filter</button></form></div>");
    body.Append("<div class='table-wrap'><table><thead><tr><th>ID</th><th>Patient</th><th>Blood Group</th><th>Units</th><th>Required By</th><th>Urgency</th><th>Requested By</th><th>Remarks</th><th>Status</th><th>Action</th></tr></thead><tbody>");
    if (rows.Count == 0) body.Append("<tr><td colspan='10' class='empty-note'>No requests match the filter.</td></tr>");
    foreach (var r in rows)
    {
        var name = s.Patients.FirstOrDefault(p => p.Id == r.PatientId)?.Name ?? "-";
        string actionCell = r.ActionDate;
        if (r.Status == "Pending")
        {
            int available = stock.TryGetValue(r.BloodGroup, out var units) ? units : 0;
            actionCell = $"<form method='post' action='/requests/approve' class='inline-form'><input type='hidden' name='id' value='{r.Id}'/><button class='btn btn-sm btn-green'>Approve</button></form> ";
            if (available < r.Units) actionCell += $"<span class='empty-note'>Only {available} unit(s) available</span> ";
            actionCell += $"<form method='post' action='/requests/reject' class='inline-form'><input type='hidden' name='id' value='{r.Id}'/><button class='btn btn-sm btn-orange'>Reject</button></form>";
        }
        else if (r.Status == "Approved")
        {
            actionCell =
                $"<form method='post' action='/history/complete' class='inline-form'><input type='hidden' name='id' value='{r.Id}'/><button class='btn btn-sm btn-green'>Complete</button></form> " +
                $"<form method='post' action='/history/cancel' class='inline-form'><input type='hidden' name='id' value='{r.Id}'/><button class='btn btn-sm btn-gray'>Cancel</button></form>";
        }
        body.Append($"<tr><td>#{r.Id}</td><td>{E(name)}</td><td>{Pill(r.BloodGroup)}</td><td>{r.Units}</td><td>{E(r.RequiredBy)}</td><td>{E(r.Urgency)}</td><td>{E(r.RequestedBy)}</td><td>{E(r.Remarks)}</td><td>{Badge(r.Status)}</td><td>{actionCell}</td></tr>");
    }
    body.Append("</tbody></table></div></div>");

    body.Append("<div class='panel'><h3>&#128202; Request Summary</h3><div class='stats-grid small'>");
    foreach (var st in new[] { "Pending", "Approved", "Rejected", "Completed" })
        body.Append($"<div class='stat-card'><div class='stat-info'><h3>{s.Requests.Count(r => r.Status == st)}</h3><p>{st}</p></div></div>");
    body.Append("</div></div></div></section>");
    return Layout("Request History", "history", body.ToString(), msg);
}

static string Stock(Store s)
{
    var stock = s.Stock();
    int totalUnits = stock.Values.Sum();
    var body = new StringBuilder();
    body.Append("<section class='page'><div class='container'>");
    body.Append("<h2 class='section-title'>Blood <span>Stock</span></h2><p class='section-subtitle'>Live availability of every blood group</p>");
    body.Append($"<div class='panel'><h3>{totalUnits} unit(s) currently available</h3><p>{s.Donors.Count} donor(s) registered; {s.Donations.Count} donation(s) recorded. Only recorded donations add blood units to stock.</p><a class='btn btn-primary' href='/donations'>Record a Donation</a></div>");
    body.Append("<div class='stock-grid'>");
    foreach (var kv in stock)
    {
        int units = kv.Value;
        string level = units < Store.CriticalLimit ? "critical" : units < Store.LowLimit ? "low" : "ok";
        string label = level == "critical" ? "CRITICAL" : level == "low" ? "LOW" : "AVAILABLE";
        string badgeName = level == "critical" ? "critical" : level == "low" ? "low" : "approved";
        int pct = Math.Min(100, units * 100 / 15);
        body.Append($"""
            <div class='stock-card level-{level}'>
              <div class='stock-drop'><span>{E(kv.Key)}</span></div>
              <div class='stock-units'>{units} <small>unit(s)</small></div>
              <span class='badge badge-{badgeName}'>{label}</span>
              <div class='stock-bar'><div class='stock-bar-fill' style='width:{pct}%'></div></div>
            </div>
            """);
    }
    body.Append("</div>");
    body.Append("""
        <div class='panel'><h3>&#8505;&#65039; Stock Rules</h3><ul class='rules'>
        <li><strong>Donation</strong> adds units to stock automatically.</li>
        <li><strong>Approving</strong> a request deducts units (only if available).</li>
        <li><strong>Cancelling</strong> an approved request returns units to stock.</li>
        <li>A group is <span class='badge badge-critical'>Critical</span> below 3 units and <span class='badge badge-low'>Low</span> below 6 units.</li>
        </ul></div></div></section>
        """);
    return Layout("Blood Stock", "stock", body.ToString());
}

// ============================================================
//  DATA MODEL + STORE  (C#)
// ============================================================
public class Donor { public int Id; public string Name = ""; public int Age; public string Gender = ""; public string BloodGroup = ""; public string Phone = ""; public string Email = ""; public string Address = ""; }
public class Patient { public int Id; public string Name = ""; public int Age; public string Gender = ""; public string BloodGroup = ""; public string Phone = ""; public string Hospital = ""; public string Reason = ""; }
public class Donation { public int Id; public int DonorId; public string BloodGroup = ""; public string Date = ""; public int Units; public int Volume = 450; public string Place = ""; }
public class BloodRequest { public int Id; public int PatientId; public string BloodGroup = ""; public int Units; public string RequiredBy = ""; public string Urgency = "Normal"; public string RequestedBy = ""; public string Remarks = ""; public string Status = "Pending"; public string ActionDate = ""; }

public class Store
{
    public static readonly string[] Groups = { "A+", "A-", "B+", "B-", "AB+", "AB-", "O+", "O-" };
    public const int CriticalLimit = 3;
    public const int LowLimit = 6;

    public List<Donor> Donors { get; set; } = new();
    public List<Patient> Patients { get; set; } = new();
    public List<Donation> Donations { get; set; } = new();
    public List<BloodRequest> Requests { get; set; } = new();
    public int Seq { get; set; } = 1000;

    static readonly string DataFile = "bloodbank_data.json";

    public static Store Load()
    {
        try
        {
            if (File.Exists(DataFile))
                return JsonSerializer.Deserialize<Store>(File.ReadAllText(DataFile),
                    new JsonSerializerOptions { IncludeFields = true }) ?? new Store();
        }
        catch { /* corrupted file -> start fresh */ }
        return new Store();
    }

    public void Save() => File.WriteAllText(DataFile,
        JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true, IncludeFields = true }));

    public int Next() => ++Seq;

    public Dictionary<string, int> Stock()
    {
        var s = Groups.ToDictionary(g => g, _ => 0);
        foreach (var d in Donations)
            if (s.ContainsKey(d.BloodGroup)) s[d.BloodGroup] += d.Units;
        foreach (var r in Requests)
            if ((r.Status == "Approved" || r.Status == "Completed") && s.ContainsKey(r.BloodGroup))
                s[r.BloodGroup] -= r.Units;
        return s;
    }
}

// ============================================================
//  STYLESHEET  (red/dark theme)
// ============================================================
static class Styles
{
    public const string Css = """
    *{padding:0;margin:0;box-sizing:border-box}
    :root{--primary:#e63946;--primary-dark:#c1121f;--dark:#1a1a2e;--darker:#0f0f1a;--light:#f8f9fa;--gray:#6c757d;--light-gray:#e9ecef;--white:#fff;--green:#2a9d8f;--orange:#f77f00}
    body{font-family:'Montserrat',sans-serif;color:var(--dark);line-height:1.6;background:var(--light);overflow-x:hidden}
    a{text-decoration:none;color:inherit}ul{list-style:none}main{display:block}
    .container{max-width:1200px;margin:0 auto;padding:0 20px}
    .navbar{position:fixed;top:0;left:0;width:100%;background:var(--darker);z-index:1000;box-shadow:0 10px 30px rgba(0,0,0,.1)}
    .nav-container{max-width:1300px;margin:0 auto;padding:0 20px;display:flex;align-items:center;justify-content:space-between;height:68px;flex-wrap:wrap}
    .nav-logo{font-size:1rem;font-weight:800;color:var(--white);max-width:280px;line-height:1.2}.nav-logo span{color:var(--primary)}.logo-drop{color:var(--primary)}
    .nav-menu{display:flex;gap:8px;flex-wrap:wrap}
    .nav-link{color:var(--light-gray);font-weight:500;font-size:.9rem;padding:8px 14px;border-radius:6px}
    .nav-link:hover{color:#fff;background:rgba(230,57,70,.25)}.nav-link.active{color:#fff;background:var(--primary)}
    .page{padding-top:68px;min-height:100vh;animation:fadeIn .4s ease}
    @keyframes fadeIn{from{opacity:0;transform:translateY(12px)}to{opacity:1;transform:translateY(0)}}
    .section-title{font-size:2.4rem;font-weight:700;text-align:center;margin:40px 0 10px}.section-title span{color:var(--primary)}
    .section-subtitle{text-align:center;color:var(--gray);margin-bottom:35px}
    .hero-banner{background:linear-gradient(135deg,var(--darker),var(--primary-dark));color:#fff;text-align:center;padding:100px 20px 70px}
    .hero-banner h1{font-size:3rem;font-weight:800}.hero-banner h1 span{color:var(--primary)}
    .hero-banner p{max-width:640px;margin:18px auto 30px;color:var(--light-gray)}
    .hero-buttons{display:flex;gap:15px;justify-content:center;flex-wrap:wrap}
    .btn{display:inline-block;padding:12px 30px;border:none;border-radius:8px;font-family:inherit;font-size:.95rem;font-weight:600;cursor:pointer}
    .btn-primary{background:var(--primary);color:#fff}.btn-primary:hover{background:var(--primary-dark)}
    .btn-secondary{background:transparent;color:#fff;border:2px solid var(--primary)}.btn-secondary:hover{background:var(--primary)}
    .btn-link{background:var(--dark);color:#fff}.btn-link:hover{background:var(--primary)}
    .btn-sm{padding:6px 14px;font-size:.8rem;border-radius:6px}
    .btn-green{background:var(--green);color:#fff}.btn-orange{background:var(--orange);color:#fff}.btn-gray{background:var(--gray);color:#fff}.btn-danger{background:var(--primary-dark);color:#fff}
    .stats-grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(180px,1fr));gap:18px;margin-bottom:40px}
    .stat-card{background:#fff;border-radius:12px;padding:22px 18px;display:flex;align-items:center;gap:14px;box-shadow:0 10px 30px rgba(0,0,0,.1);border-left:5px solid var(--primary)}
    .stat-card.stat-danger{border-left-color:var(--primary-dark)}.stat-icon{font-size:2rem}.stat-info h3{font-size:1.7rem;font-weight:800}.stat-info p{font-size:.82rem;color:var(--gray)}
    .stats-grid.small .stat-card{padding:15px}.stats-grid.small .stat-info h3{font-size:1.3rem}
    .panel{background:#fff;border-radius:12px;padding:25px;box-shadow:0 10px 30px rgba(0,0,0,.1);margin-bottom:30px}.panel h3{margin-bottom:15px;font-size:1.15rem}
    .home-columns{display:grid;grid-template-columns:1fr 1fr;gap:25px;margin-bottom:30px}.empty-note{color:var(--gray);font-style:italic;font-size:.9rem}
    .alert-row{display:flex;justify-content:space-between;align-items:center;padding:10px 14px;border-radius:8px;background:rgba(230,57,70,.08);margin-bottom:8px;font-size:.9rem}.alert-row strong{color:var(--primary-dark)}
    .mini-row{display:flex;justify-content:space-between;padding:8px 12px;border-bottom:1px solid var(--light-gray);font-size:.88rem}.mini-row:last-child{border-bottom:none}
    .steps{display:grid;grid-template-columns:repeat(auto-fit,minmax(200px,1fr));gap:20px}.step{text-align:center;padding:18px 12px;border-radius:10px;background:var(--light)}
    .step-num{display:inline-flex;align-items:center;justify-content:center;width:38px;height:38px;border-radius:50%;background:var(--primary);color:#fff;font-weight:700;margin-bottom:10px}
    .step h4{margin-bottom:6px}.step p{font-size:.83rem;color:var(--gray)}
    .form-panel{background:#fff;border-radius:12px;padding:28px;box-shadow:0 10px 30px rgba(0,0,0,.1);margin-bottom:35px}.form-panel h3{margin-bottom:18px}
    .form-grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(240px,1fr));gap:16px;margin-bottom:20px}
    .form-group{display:flex;flex-direction:column}.form-group.full{grid-column:1/-1}
    .form-group label{font-size:.82rem;font-weight:600;color:var(--gray);margin-bottom:6px}
    .form-group input,.form-group select{padding:10px 12px;border:1.5px solid var(--light-gray);border-radius:8px;font-family:inherit;font-size:.92rem;background:var(--light)}
    .form-group input:focus,.form-group select:focus{outline:none;border-color:var(--primary);background:#fff}
    .table-panel{background:#fff;border-radius:12px;padding:25px;box-shadow:0 10px 30px rgba(0,0,0,.1);margin-bottom:35px}
    .table-head{display:flex;justify-content:space-between;align-items:center;gap:15px;flex-wrap:wrap;margin-bottom:15px}.table-head h3{font-size:1.15rem}
    .search-box{padding:9px 14px;border:1.5px solid var(--light-gray);border-radius:8px;font-family:inherit;min-width:230px}
    .filter-row{display:flex;gap:12px;flex-wrap:wrap}.filter-row select{padding:9px 12px;border:1.5px solid var(--light-gray);border-radius:8px;font-family:inherit;background:#fff}
    .table-wrap{overflow-x:auto}table{width:100%;border-collapse:collapse;font-size:.88rem}
    thead th{background:var(--darker);color:#fff;text-align:left;padding:12px 14px;font-weight:600;white-space:nowrap}
    tbody td{padding:11px 14px;border-bottom:1px solid var(--light-gray);white-space:nowrap}tbody tr:hover{background:rgba(230,57,70,.05)}.inline-form{display:inline}
    .group-pill{display:inline-block;background:var(--primary);color:#fff;font-weight:700;padding:3px 10px;border-radius:20px;font-size:.8rem}
    .badge{display:inline-block;padding:4px 12px;border-radius:20px;font-size:.75rem;font-weight:700}
    .badge-pending{background:#fdf0d5;color:var(--orange)}.badge-approved,.badge-ok{background:#d8f3dc;color:var(--green)}.badge-rejected{background:#fde3e5;color:var(--primary-dark)}
    .badge-completed{background:#e0e7ff;color:#3a4db1}.badge-critical{background:var(--primary-dark);color:#fff}.badge-low{background:var(--orange);color:#fff}.badge-urgent{background:#fde3e5;color:var(--primary-dark)}
    .availability-box select{padding:10px 12px;border:1.5px solid var(--light-gray);border-radius:8px;font-family:inherit;background:var(--light)}
    .avail-row{display:flex;align-items:center;gap:14px;flex-wrap:wrap}.avail-result{font-weight:700}.avail-result.ok{color:var(--green)}.avail-result.fail{color:var(--primary-dark)}
    .stock-grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(240px,1fr));gap:22px;margin-bottom:35px}
    .stock-card{background:#fff;border-radius:14px;padding:26px 20px;text-align:center;box-shadow:0 10px 30px rgba(0,0,0,.1);border-top:5px solid var(--green)}
    .stock-card.level-low{border-top-color:var(--orange)}.stock-card.level-critical{border-top-color:var(--primary-dark)}
    .stock-drop{width:64px;height:64px;margin:0 auto 12px;border-radius:50% 50% 50% 4px;transform:rotate(-45deg);background:linear-gradient(135deg,var(--primary),var(--primary-dark));display:flex;align-items:center;justify-content:center}
    .stock-drop span{transform:rotate(45deg);color:#fff;font-weight:800;font-size:1.15rem}
    .stock-units{font-size:2.2rem;font-weight:800;margin:8px 0 2px}.stock-units small{font-size:.9rem;color:var(--gray);font-weight:600}.stock-card p{font-size:.82rem;color:var(--gray);margin-bottom:10px}
    .stock-bar{height:8px;background:var(--light-gray);border-radius:4px;overflow:hidden;margin-top:12px}.stock-bar-fill{height:100%;border-radius:4px;background:var(--green)}
    .level-low .stock-bar-fill{background:var(--orange)}.level-critical .stock-bar-fill{background:var(--primary-dark)}
    .rules li{padding:6px 0;font-size:.9rem}.rules li::before{content:"\1FA78";margin-right:8px}
    .toast{position:fixed;bottom:30px;left:50%;transform:translateX(-50%);background:var(--darker);color:#fff;padding:14px 28px;border-radius:10px;border-left:5px solid var(--primary);box-shadow:0 10px 30px rgba(0,0,0,.1);font-size:.9rem;font-weight:500;z-index:2000;max-width:90vw}
    .footer{background:var(--darker);color:var(--light-gray);text-align:center;padding:22px;font-size:.85rem}
    @media(max-width:950px){.home-columns{grid-template-columns:1fr}.hero-banner h1{font-size:2.2rem}.nav-container{height:auto;padding:12px 20px}}
    """;
}
