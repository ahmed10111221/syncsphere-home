# Lighting Module Documentation

## Overview and objectives

Lighting is a database-based simulation in the Smart Home WinForms application. It discovers the signed-in user's SQL Server devices, applies lighting controls, and writes an activity log. It uses the same device power state as Dashboard, Devices, Rooms, Automation, and Energy. It does not communicate with physical bulbs.

### Requirements implemented

- Load Lighting devices with their actual names, rooms, online and power state, and saved settings. Filter the cards, summary, color controls, and activity by room.
- Control individual, room, and whole-home power. Skip offline devices. Set brightness, compatible RGB color, and favorites. Apply the existing Night and Relax presets.
- Display active, inactive, offline, total, and room counts plus average effective brightness. Show database brightness samples in the graph and inspect individual actions in Activity.
- Persist meaningful changes, scope all Lighting queries by session ownership, and respect device-notification preferences.
- Retain the existing purple theme, cards, swatches, slider, quick actions, and GDI+ visualization. Keep SQL off the UI thread, avoid duplicate writes, and reuse controls across refreshes.

## Database design

The database is `SmartHomeDB` on `(localdb)\MSSQLLocalDB`. The existing table definitions are documented in [Lighting_Module_Analysis.md](Lighting_Module_Analysis.md). The SQL appendix below includes the original core and Lighting definitions, and the additive migration required by the completed module. Run the migration on an already initialized SmartHomeDB. The older sample and setup scripts are historical source.

| Table | Primary key and role |
|---|---|
| `Users` | `UserID`. Owns Rooms, preferences and Notifications. Lighting never reads an email or password hash. |
| `Rooms` | `RoomID`; `UserID` foreign key. Supplies room name/type and determines ownership. |
| `Devices` | `DeviceID`; `RoomID` foreign key. Holds device type, name, `IsOn`, and `IsOnline`. No duplicate power column was added. |
| `LightingSettings` | `RoomID` is both primary key and foreign key. Existing room-level brightness, color, favorite and auto-off fields are preserved. Positive brightness, valid color, and favorite can provide first-use defaults. |
| `DeviceLightingSettings` | New `DeviceID` primary key and cascading foreign key to Devices; `Brightness tinyint` 1–100 (default 75), `LightColor char(7)` validated uppercase RGB (default purple), `IsFavorite bit` (default false), `UpdatedAt datetime2(7)` (SQL Server current time). The primary key indexes the join. |
| `LightingHistory` | Existing identity `HistoryID` and `RoomID` foreign key, brightness check 0–100 and timestamp default. New nullable `DeviceID int`, `ActionType nvarchar(32)`, `PreviousValue nvarchar(100)`, and `NewValue nvarchar(100)` preserve legacy rows. |
| `UserSettings` and `Notifications` | Existing preference and notification tables used by NotificationService. |
| `EnergyReadings` | Existing device-linked energy simulation table. Lighting does not write it. |

```mermaid
erDiagram
    USERS ||--o{ ROOMS : owns
    USERS ||--o| USERSETTINGS : configures
    USERS ||--o{ NOTIFICATIONS : receives
    ROOMS ||--o{ DEVICES : contains
    ROOMS ||--o| LIGHTINGSETTINGS : defaults
    ROOMS ||--o{ LIGHTINGHISTORY : records
    DEVICES ||--o| DEVICELIGHTINGSETTINGS : configures
    DEVICES ||--o{ ENERGYREADINGS : consumes
```

The history device ID is a value captured at write time. A device can be removed using existing Devices or Rooms functionality without orphaning a live settings row or blocking deletion. Its activity remains under the original room and can display the archived device ID. Existing room deletion already previews and deletes that room’s LightingHistory rows. The `IX_LightingHistory_Room_Recorded` index supports room ownership joins and recent-history lookups. The migration can be rerun and neither changes existing rows nor creates sample records.

## File layout and responsibilities

| File | Purpose |
|---|---|
| `classes/LightingRepository.cs` | Typed device and change models, ownership checks, SQL reads, batch writes, and history. |
| `Database/32_CompleteLightingModule.sql` | Transactional, repeatable schema migration. |
| `UserControls/LightingDashboardUserControl.cs` and Designer | Page composition, action routing, device card cache, filter, activity viewer, refresh, and responsive layout. |
| `UserControls/LightingCardUserControl.cs` and Designer | Individual settings, power, brightness preview, favorite, and online status. |
| `UserControls/ColorControlUserControl.cs` and Designer | Color swatches, gradient and native color picker. |
| `UserControls/QuickActionsUserControl.cs` and Designer | All On, All Off, Night, and Relax. |
| `UserControls/SystemOverviewUserControl.cs` and Designer | Scoped Lighting statistics and gauge. |
| `UserControls/LightingVisualizationControl.cs` | Composes both interactive drawings using the current snapshot. |
| `Controls/LightSourcePanel.cs`, `Controls/LightingGraphPanel.cs` | Glow display, current rooms, sample chart, hit testing, and visual selection. |
| `Forms/RoomSettingsForm.cs` and Designer | Reused individual editor. In device mode the name is read-only and unsupported color/auto-off controls are disabled. |
| `classes/DatabaseConnection.cs`, `DatabaseHelper.cs`, `UserSession.cs`, `NotificationService.cs` | Existing shared infrastructure. |
| `classes/AppColors.cs`, `AppData.cs`, and shared custom controls | Palette, compatible room drawing and editor model, reusable drawing and input primitives. The live Lighting page does not bind the legacy static rooms or subscribe to their global change event. |

Legacy prototypes and controls are retained for compatibility. Their code is in the appendix. Room photos are referenced through existing designer resources. Image binaries and compiled outputs are outside the source appendix.

## ADO.NET, queries, and CRUD

1. `DatabaseConnection.GetConnection` supplies the existing Windows-authenticated SqlConnection. `LoadAsync` opens it asynchronously. Its parameterized SqlCommand returns two result sets in one round trip. The first joins the user's Devices and Rooms and applies typed settings and defaults. The second retrieves recent room brightness samples. The reader, command, transaction and connection are disposed where applicable.
2. `ReadActivity` calls `DatabaseHelper.ExecuteQuery`, which fills a DataTable through SqlDataAdapter. The page runs that on demand on a worker thread. The query filters by owner and optional room and supplies a read-only grid. It shows color activity as well as power and brightness activity.
3. `ChangeAsync` uses one serializable transaction and one SQL batch. It creates settings lazily, updates power/settings, and inserts history for real changes. It commits only when the session still matches. Disposal rolls back an uncommitted transaction.
4. `NotificationService.CreateNotification` reuses the helper's `ExecuteScalar` preference check and `ExecuteNonQuery` insert. Notifications happen after successful transactional power or preset changes. Brightness and color do not notify.
5. Device and room creation, rename, move and deletion remain in their existing modules. Lighting has no device/room management UI and exposes no history deletion. A device deletion removes only its settings through the existing data relationship. Room deletion continues through its existing reviewed workflow.

### Important code, statement by statement

| Code | What it does |
|---|---|
| `ValidateUser(userId)` | Requires a positive active session ID equal to the captured Lighting page identity. |
| `JOIN dbo.Rooms R ON R.RoomID=D.RoomID` and `R.UserID=@UserID` | Resolve room ownership in SQL. An input ID alone grants no access. |
| `TypeSql IN LightTypes` | Classifies controlled lights using normalized device type aliases. RGB support has its own narrower list. White lights and dimmers do not receive color requests. Generic Lighting and Smart Light are treated as RGB-capable simulation types. |
| `COALESCE(S.Brightness, NULLIF(F.Brightness, 0), 75)` | Uses saved per-device brightness first, then nonzero room default, then 75%. |
| `StoredColor` | Normalizes valid RGB strings and falls back to purple for invalid legacy values. |
| `sp_getapplock` | Serializes Lighting writes for the user within the transaction. The transaction also locks the selected state against conflicting SQL updates. |
| `INSERT @Current` | Captures only the owned eligible-type targets. Optional device and room parameters narrow the selection. |
| `INSERT @Next … WHERE Online=1` | Blocks offline writes, applies capability checks, and uses the expected current power for individual toggles. |
| `COALESCE(NULLIF(@Brightness,0),Level)` | Preserves the last usable brightness when a slider reaches zero. Zero switches power off. A new positive brightness switches power on. |
| `DELETE N FROM @Next …` | Removes identical candidate rows from a temporary table variable. It never deletes stored user data. |
| `UPDATE Devices` and settings update/insert | Writes only changed matching IDs from the candidate set. The persisted Settings brightness is the remembered level; effective brightness displays zero while off. |
| `INSERT dbo.LightingHistory …` | Writes the room, device ID snapshot, effective brightness, action, and previous/new values. SQL Server supplies the timestamp. Favorites are preferences and are not logged as lighting activity. |
| `CommitAsync` | Saves every related update together. A failed update does not leave a partial history/state change. |
| `InvokeAsync` | Applies refresh results on the WinForms UI thread. |
| `brightnessDelay` | Restarts a 350 ms timer on slider movement; a held mouse capture defers the write. The card shows the preview immediately. |

## UI events and execution flow

1. The main form creates the existing Lighting control. Its constructor initializes the designer, hides the four demonstration templates, and wires one handler per live control.
2. `OnLoad` captures the active user and starts the clock and background refresh. The repository returns devices and history. `ApplySnapshot` rejects identical snapshots, populates room choices, and removes only obsolete cards. `Render` creates or updates cards keyed by device ID.
3. The room selector limits the visible list and summary. Room On/Off target that room. All On/Off, Night (20%, warm orange), and Relax (35%, soft purple) act on all online lights for the user. Presets apply color only to supported lights. Global color applies to the current room selection or all rooms when no room filter is applied.
4. Toggle, slider, favorite, and Settings actions send a typed LightingChange to the page. The page prevents overlapping writes and waits for an in-flight refresh before writing. It shows a useful result, restores the saved state when needed, and refreshes the page.
5. The clock only displays date/time. Background refresh runs every six seconds while visible and skips active slider interactions. Its snapshot comparison avoids needless repaints and the card cache preserves existing controls.
6. Activity runs one separate scoped query and opens a themed read-only dialog. The chart displays the latest saved room samples in action order, while the live chart uses current effective room brightness. Closing the page stops timers and cancels pending asynchronous reads.

## OOP and GDI+

The repository owns validation and persistence. Immutable records carry snapshot and change data. The page coordinates operations and controls without embedding SQL. Device cards encapsulate their own visual state and publish typed action requests. Existing partial classes keep Designer-generated construction separate from behavior. The original shared palette ensures compatible colors.

GDI+ drawing remains in the two visualization controls and existing drawing primitives. They use `Graphics`, anti-aliasing, rounded `GraphicsPath` objects, pens, brushes, gradients, and double buffering. Handlers dispose temporary graphics resources. The compact layout wraps cards and controls without changing their theme.

## Method guide

| Class | Methods and responsibilities |
|---|---|
| `LightingRepository` | `LoadAsync` gets owned devices and recent chart samples; `ReadActivity` gets an owned DataTable of activity; `ChangeAsync` validates/commits a typed transaction; `ValidateUser` checks session; `IsHexColor` validates input; `Parameter` and `Text` construct typed SQL parameters. The LightingDevice Brightness property derives effective brightness. |
| `LightingDashboardUserControl` | Constructor wires UI; `OnLoad` initializes session/startup; `DisposeLighting` cancels/disposes once; `StartRefresh` guards polling; `RefreshAsync` reads and marshals results; `RequestChange` coordinates writes, result feedback and optional notification; `ApplySnapshot` compares state, rebuilds changed room choices and evicts removed cards; `ShowActivity` asynchronously loads and presents the audit list; `Render` binds visible cards and stats; `ShowVisualization` projects devices/samples into room graphics; `RoomImage` selects the existing photo by room type; `UpdateAvailability` enables valid controls; `ArrangeContent` positions header, toolbar, grid, summary and charts; `SetStatus` updates changed feedback; `UpdateClock`/`timerClock_Tick` refresh date/time; `RoomChoice.ToString` displays the room label. |
| `LightingCardUserControl` | Constructor wires the debounce timer; `BindDevice` applies live data/availability; `RestoreDevice` reapplies a saved view; `CommitBrightness` submits the final slider level; `RefreshFromRoom` supports the legacy model; `UpdateView` draws state; `trackBrightness_Scroll` previews or updates legacy brightness; `btnToggle_Click` requests power; `btnSettings_Click` opens the reused editor; `lblFavorite_Click` toggles favorite; `pnlCard_Paint` is an empty legacy hook. |
| `ColorControlUserControl` | Constructor initializes controls; `GetSwatches` lists presets; `Swatch_Click`, `gradientBar_ColorPicked` and `btnCustomColor_Click` select color; `MarkSelected` changes the active swatch indicator; `SelectColor` dispatches color; `ShowColor` sets the preview. |
| `QuickActionsUserControl` | Constructor creates controls; four click handlers dispatch All On, All Off, Night, or Relax (or run legacy behavior when unbound). |
| `SystemOverviewUserControl` | Constructor creates controls; `RefreshDevices` computes current filtered stats; `RefreshData` retains legacy model support. |
| `RoomSettingsForm` | Constructor initializes rounded UI; `LoadRoom` populates an editable model; `LoadDevice` switches to device mode; `GetSwatches` enumerates colors; `trackBrightness_Scroll` previews the percentage; `Swatch_Click` picks a draft color; `btnSave_Click` updates the draft; `btnCancel_Click` closes without saving. |
| `LightingVisualizationControl` | Constructor creates and links both GDI+ surfaces; `ShowSnapshot` applies room data and saved samples; `OnResize` lays out the drawing areas. |
| `LightingGraphPanel` | Constructor configures painting; `ShowHistory` replaces the limited sample series; `RoomColor` picks palette colors; `OnPaint` delegates to `DrawLineGraph` and `DrawBarChart`; `OnMouseMove`, `OnMouseLeave`, `OnMouseClick` and `BarHitTest` coordinate hover/selection. |
| `LightSourcePanel` | Constructor configures drawing; `GetCircleBounds` calculates stage geometry; `OnPaint` draws room glows and tooltips; `OnMouseMove`, `OnMouseLeave`, `OnMouseClick`, and `HitTest` coordinate selection. |
| Shared and legacy code | `Lighting_Module_Analysis.md` documents individual methods in unchanged helpers, primitives, legacy forms, settings and overview. Designer `InitializeComponent` methods instantiate controls, set styles, and wire events; Designer `Dispose` methods release their respective containers. |

## Integration, validation and limitations

- Dashboard, Devices and Rooms continue reading `Devices.IsOn` and room ownership. Common Lighting and Smart Light types are the aliases already recognized by Dashboard quick controls. The Lighting page also recognizes additional white/dimmer and bulb aliases. Dashboard categorization itself was outside this change.
- Energy already reads online powered-on SQL devices. Its estimates are device-type based and are independent of the brightness level. Lighting writes no energy readings. Watt labels in the drawing are legacy, simulated room estimates rather than measured energy.
- Existing Automation schedules can control supported device power independently. Lighting has no schedule editor and adds no scheduler. The existing UI has no color-temperature control, so neither Kelvin persistence nor temperature presets were added. Legacy room auto-off values are retained without adding a scheduler. Auto-off editing is disabled in live device mode.
- The brightness graph displays up to 40 saved action samples and groups them by room. A sample is the changed light's effective brightness, not a reconstruction of the historical room average. Activity displays up to 100 items and uses the room filter. The database retains more history.
- Activity can display historical room samples without a device name. Positive brightness levels are remembered independently of the current power state. Multiple control clicks that request identical saved state do not create duplicate rows.
- Invalid IDs, unauthenticated sessions, missing/deleted devices, offline states, invalid inputs, stale power commands, and SQL failures are handled by validation and scoped selection. UI messages do not display connection credentials or raw SQL errors. If a new database lacks the migration, the page displays a setup message.

## Testing and reproducible checks

### Executed successfully

- Incremental `dotnet build WinFormsApp2.csproj --no-restore -clp:ErrorsOnly` reported zero errors and 98 warnings.
- SQLCMD applied the migration twice against the existing LocalDB. Counts remained four room settings rows and twelve history rows immediately after migration.
- The WinForms test hosted the real Lighting control under an application message loop. It checked opening and filtering, individual ON/OFF, saved brightness and restoration, debounced slider writes, supported and unsupported color, room ON/OFF, all ON/OFF, Night and Relax, offline controls, scoped metrics, no-op deduplication, the database Activity dialog, and compact layout.
- With a second account, the test verified separate cards, rejection of a foreign device command, and a disabled notification preference. An enabled preference generated a Lighting notification.
- The test also checked persisted values after reopening the page, an external rename picked up by polling without replacing the card, automatic settings cleanup for a deleted disposable device, retention of its room audit history, and the empty state.
- Both disposable accounts and their test records were removed. The original history count was unchanged.

### Manual verification paths

Use a disposable account, two rooms, and online RGB, offline RGB, and non-Lighting example devices. The tests above ran in a harness. These paths cover the full navigation and additional boundaries.

1. Start the app and open Lighting from the sidebar. Compare the visible list with Devices. Verify each supported light has a room, power state, online state, and brightness.
2. Turn an online device on and off. Open Dashboard and Devices and allow their normal refresh. Confirm matching power for the tested device type and whether the Dashboard category counter recognizes that type.
3. Change brightness, set it to zero, then power on. Confirm zero means off and positive brightness is restored. Drag continuously and check Activity for a single final write when the operation finished.
4. Use the swatches, gradient, and native dialog on the RGB selection. Confirm colors persist and a white-only device ignores global color. Open the individual Settings form and verify Save and Cancel; verify Favorite survives reopening.
5. Select one room, check the summary, use Room Lights ON/OFF, and compare the second room. Return to All Rooms. Test All On, All Off, Night and Relax. Click the same command repeatedly and confirm unchanged state does not create more history or notifications.
6. Open Activity and confirm correct before/after values and ordering. Test both notification preferences. Verify an offline device remains unchanged.
7. In Devices add, rename, move, and remove one disposable light. Return to Lighting or allow six seconds for automatic refresh. Confirm no unrelated or deleted devices appear.
8. Quit the whole application and restart it. Sign in and verify power, color, saved brightness and favorites. Switch to a different account and check room/device/activity isolation.
9. Use a separate LocalDB test environment to cause a connection error. Open Lighting, verify the error message, restore connectivity, and verify polling recovers. Do not stop a shared database that others are using.
10. With an online test light on, wait for an Energy simulator cycle; compare device selection and the new reading. Turn the light off and check that it is excluded on the next cycle. The compatibility contract is `Devices.IsOn` plus `Devices.IsOnline`; the Lighting harness did not execute the Energy simulator.
11. Resize the main window, scroll through a multi-row card list, navigate away during a refresh, and return. Check card reuse, control readability, and that refresh does not interrupt slider interaction.
12. Color-temperature and Lighting schedule cases are inapplicable to the current UI. Existing Automation schedules can be tested separately through Automation.

## University discussion questions

1. **What is this module?** It is a Lighting control page for simulated smart lights.
2. **What platform runs it?** Windows Forms on .NET 9.
3. **Where does it save data?** SQL Server LocalDB, in SmartHomeDB.
4. **Does it communicate with real bulbs?** No. It changes simulated device records.
5. **What was hardcoded before?** Four room objects and their demonstration brightness and power values.
6. **What identifies a light?** Its device ID and a supported device type.
7. **What identifies the owner?** The user ID on the device's room.
8. **Where is power stored?** In Devices.IsOn.
9. **Where is connectivity stored?** In Devices.IsOnline.
10. **Where is remembered brightness saved?** In DeviceLightingSettings.
11. **Why is stored brightness positive?** So the app can remember the last usable level when the light is off.
12. **What happens at brightness zero?** The light turns off while keeping its saved positive level.
13. **What happens at positive brightness?** That level is saved and power turns on.
14. **What color format is used?** An RGB string such as #7B48F6.
15. **Can a white light change color?** The page skips it during color commands.
16. **Can an offline light be controlled?** No. Both the UI and SQL reject control commands for it.
17. **How is default brightness chosen?** Saved device settings first, then a positive room default, then 75%.
18. **Why keep LightingSettings?** Existing room preferences and data remain useful as defaults.
19. **What does LightingHistory store?** The room, device audit ID, timestamp, action, and before/after values.
20. **Why is the audit device ID nullable?** Old room-only brightness history did not have device IDs.
21. **Why does deleting a light preserve its audit entry?** History belongs to the room and retains the original device ID as a value.
22. **What deletes per-device settings?** The existing device relationship cascades to the new settings row.
23. **Why add an index?** To help the database retrieve recent records by room.
24. **What is a primary key?** A column or group of columns that identifies a row uniquely.
25. **What is a foreign key?** A database rule linking one table to another.
26. **What does a transaction protect?** Device power, settings, and history either save together or roll back.
27. **What is a parameterized query?** SQL that receives values through named parameters.
28. **What is the purpose of UserSession?** It supplies the current signed-in user ID.
29. **Can passing another user's device ID change it?** No. The SQL matches both the device and its room owner.
30. **What does ADO.NET do here?** It lets C# read and write SQL Server data.
31. **Why use an asynchronous reader?** The Lighting window can remain responsive while SQL runs.
32. **Where is SqlDataAdapter used?** The Activity query uses DatabaseHelper to fill a DataTable.
33. **What is a data snapshot?** One loaded view of the user's lights and recent chart samples.
34. **Why store cards in a dictionary?** To find and update an existing card by device ID.
35. **What is debouncing?** Waiting briefly after slider movement before saving the final value.
36. **How are duplicate history rows prevented?** Requests that would cause no state change are removed before writing.
37. **What does the Night preset do?** It applies 20% brightness and warm orange where color is supported.
38. **What does the Relax preset do?** It applies 35% brightness and a soft purple where supported.
39. **Why are presets scoped to the current user?** They must never affect another home's devices.
40. **When is a notification sent?** After a real power or preset change if the user allows device notifications.
41. **How does Dashboard see power changes?** It reads the same Devices record during its own refresh.
42. **How does Energy see the change?** It already selects online devices whose power is on.
43. **Does brightness change Energy usage in the current simulator?** No. The simulator estimates power using device type.
44. **Was a new scheduler added?** No. The Lighting UI has no scheduler and the app already has Automation.
45. **Where is GDI+ used?** It draws glows, charts, rounded edges, swatches, sliders, and gauges.
46. **What is double buffering?** Drawing a frame offscreen before showing it to reduce flicker.
47. **What happens when the page closes?** Its timers are disposed and pending asynchronous refresh work is canceled.
48. **Why separate repository and UI classes?** Each has a simpler responsibility and the SQL can be tested independently.
49. **How can you tell whether a feature was tested?** The executed-test section records observed results and lists separate manual checks.
50. **What must another installation do?** Apply the additive Lighting migration to its existing SmartHomeDB before using the page.

## Complete source and SQL appendix

Each block below reproduces the named file from the working tree. The historical setup scripts are included for reference and should not be applied over an existing database without review.

### `UserControls/LightingDashboardUserControl.cs`

```csharp
using System.ComponentModel;
using System.Globalization;
using Microsoft.Data.SqlClient;
using WinFormsApp2.classes;
using WinFormsApp2.Controls;

namespace WinFormsApp2.UserControls;

public partial class LightingDashboardUserControl : UserControl
{
    private readonly LightingRepository repository = new();
    private readonly Dictionary<int, LightingCardUserControl> cards = new();
    private readonly List<LightingCardUserControl> visibleCards = new();
    private readonly CancellationTokenSource lifetime = new();
    private readonly System.Windows.Forms.Timer refreshTimer = new() { Interval = 6000 };
    private readonly ComboBox roomFilter = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 205 };
    private readonly Button roomOn = new() { Text = "Room lights on" };
    private readonly Button roomOff = new() { Text = "Room lights off" };
    private readonly Button activity = new() { Text = "Activity" };
    private readonly Label status = new() { AutoEllipsis = true, Height = 26 };
    private readonly FlowLayoutPanel toolbar = new();
    private LightingSnapshot snapshot = new([], []);
    private Task? pendingRefresh;
    private LightingCardUserControl[] templates = [];
    private int userId;
    private bool initialized;
    private bool loaded;
    private bool updatingRooms;
    private bool busy;
    private bool openingActivity;

    public LightingDashboardUserControl()
    {
        InitializeComponent();
        Disposed += DisposeLighting;
        if (LicenseManager.UsageMode == LicenseUsageMode.Designtime)
            return;

        DoubleBuffered = true;
        templates = [cardLivingRoom, cardBedroom, cardKitchen, cardBathroom];
        foreach (var template in templates)
            template.Hide();

        lblSubtitle.Text = "Manage your simulated lighting devices";
        roomFilter.AccessibleName = "Filter lights by room";
        roomFilter.ForeColor = ForeColor;
        roomFilter.BackColor = BackColor;
        toolbar.Controls.Add(roomFilter);
        foreach (var button in new[] { roomOn, roomOff, activity })
        {
            button.Size = new Size(135, 32);
            button.FlatStyle = FlatStyle.Flat;
            button.BackColor = AppColors.PrimaryPurple;
            toolbar.Controls.Add(button);
        }
        Controls.AddRange([toolbar, status]);
        roomFilter.SelectedIndexChanged += (_, _) =>
        {
            if (!updatingRooms)
                Render();
        };
        roomOn.Click += (_, _) => RequestChange(new(LightingAction.Power, RoomId: SelectedRoom, On: true));
        roomOff.Click += (_, _) => RequestChange(new(LightingAction.Power, RoomId: SelectedRoom, On: false));
        activity.Click += ShowActivity;
        quickActions.ChangeRequested += RequestChange;
        colorControl.ChangeRequested += change => RequestChange(change with { RoomId = SelectedRoom });
        refreshTimer.Tick += (_, _) =>
        {
            if (Visible && !busy && !cards.Values.Any(card => card.HasBrightnessPreview))
                StartRefresh();
        };
        SizeChanged += (_, _) => ArrangeContent();
        systemOverview.RefreshDevices([]);
        UpdateAvailability();
    }

    private void DisposeLighting(object? sender, EventArgs e)
    {
        Disposed -= DisposeLighting;
        refreshTimer.Stop();
        refreshTimer.Dispose();
        lifetime.Cancel();
        lifetime.Dispose();
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        if (initialized || DesignMode || templates.Length == 0)
            return;
        initialized = true;
        userId = UserSession.UserID;
        UpdateClock();
        timerClock.Start();
        Render();
        if (Active)
        {
            StartRefresh();
            refreshTimer.Start();
        }
    }

    private bool Active => userId > 0 && userId == UserSession.UserID && !IsDisposed && !Disposing;
    private int? SelectedRoom => (roomFilter.SelectedItem as RoomChoice)?.Id;
    private sealed record RoomChoice(int? Id, string Name)
    {
        public override string ToString() => Name;
    }

    private void StartRefresh()
    {
        if (Active && !busy && (pendingRefresh is null || pendingRefresh.IsCompleted))
            pendingRefresh = RefreshAsync(lifetime.Token);
    }

    private async Task RefreshAsync(CancellationToken token)
    {
        try
        {
            var next = await repository.LoadAsync(userId, token).ConfigureAwait(false);
            if (!token.IsCancellationRequested && !IsDisposed && IsHandleCreated)
                await InvokeAsync(() => { if (Active) ApplySnapshot(next); }, token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (InvalidOperationException) when (token.IsCancellationRequested || UserSession.UserID != userId) { }
        catch (SqlException ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            if (!token.IsCancellationRequested && !IsDisposed && IsHandleCreated)
                await InvokeAsync(() =>
                {
                    if (Active)
                        SetStatus(ex.Number is 207 or 208
                            ? "Lighting database setup is incomplete. Apply the Lighting migration."
                            : "Could not load lights. Check the database connection.");
                }, token).ConfigureAwait(false);
        }
    }

    private async void RequestChange(LightingChange change)
    {
        if (busy || !Active)
            return;

        busy = true;
        UpdateAvailability();
        var token = lifetime.Token;
        string? message = null;
        try
        {
            if (pendingRefresh is { } pending)
                await pending;
            token.ThrowIfCancellationRequested();
            var result = await repository.ChangeAsync(userId, change, token);
            if (!Active || token.IsCancellationRequested)
                return;

            message = result.Matched == 0 ? "No matching lights are available for this account." :
                result.Online == 0 ? "The selected lights are offline." :
                result.Eligible == 0 ? "The light changed elsewhere or does not support this action." :
                result.Changed == 0 ? "The selected lights already have these settings." :
                $"Updated {result.Changed} light(s).";
            await RefreshAsync(token);

            if (result.Changed > 0 && change.Action is LightingAction.Power or LightingAction.Night or LightingAction.Relax)
            {
                int owner = userId;
                string title = change.Action is LightingAction.Night or LightingAction.Relax
                    ? $"{change.Action} lighting preset" : change.On == true ? "Lights turned on" : "Lights turned off";
                _ = Task.Run(() => NotificationService.CreateNotification(owner, title,
                    $"Updated {result.Changed} of your lights.", "Lighting"));
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex) when (ex is SqlException or ArgumentException or InvalidOperationException)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            message = "Could not update the light. Refresh the page and try again.";
        }
        finally
        {
            if (Active && !token.IsCancellationRequested)
            {
                busy = false;
                if (change.DeviceId is int id && cards.TryGetValue(id, out var card) &&
                    snapshot.Devices.Find(item => item.Id == id) is { } saved)
                    card.RestoreDevice(saved);
                UpdateAvailability();
                if (message is not null)
                    SetStatus(message);
            }
        }
    }

    private void ApplySnapshot(LightingSnapshot next)
    {
        if (loaded && snapshot.Devices.SequenceEqual(next.Devices) && snapshot.History.SequenceEqual(next.History))
            return;
        loaded = true;
        snapshot = next;
        var rooms = next.Devices.Select(item => new RoomChoice(item.RoomId, item.Room)).Distinct().ToList();
        rooms.Insert(0, new(null, "All rooms"));
        if (!roomFilter.Items.Cast<RoomChoice>().SequenceEqual(rooms))
        {
            var selected = SelectedRoom;
            updatingRooms = true;
            roomFilter.BeginUpdate();
            try
            {
                roomFilter.Items.Clear();
                roomFilter.Items.AddRange(rooms.Cast<object>().ToArray());
                roomFilter.SelectedIndex = Math.Max(0, rooms.FindIndex(room => room.Id == selected));
            }
            finally
            {
                roomFilter.EndUpdate();
                updatingRooms = false;
            }
        }

        var ids = next.Devices.Select(item => item.Id).ToHashSet();
        foreach (int id in cards.Keys.Where(id => !ids.Contains(id)).ToArray())
        {
            cards[id].Dispose();
            cards.Remove(id);
        }
        Render();
    }

    private async void ShowActivity(object? sender, EventArgs e)
    {
        if (!Active || openingActivity)
            return;
        openingActivity = true;
        UpdateAvailability();
        int? room = SelectedRoom;
        var token = lifetime.Token;
        try
        {
            using var rows = await Task.Run(() => repository.ReadActivity(userId, room), token);
            if (!Active || token.IsCancellationRequested)
                return;
            using var dialog = new Form
            {
                Text = "Lighting activity",
                StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(820, 390),
                MinimumSize = new Size(500, 250),
                BackColor = BackColor,
                ForeColor = ForeColor,
                Font = Font,
                ShowInTaskbar = false
            };
            using var grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                RowHeadersVisible = false,
                BackgroundColor = BackColor,
                EnableHeadersVisualStyles = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                DataSource = rows
            };
            grid.DefaultCellStyle.BackColor = BackColor;
            grid.DefaultCellStyle.ForeColor = ForeColor;
            grid.ColumnHeadersDefaultCellStyle.BackColor = AppColors.PrimaryPurple;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            dialog.Controls.Add(grid);
            dialog.Controls.Add(new Label
            {
                Dock = DockStyle.Top,
                Padding = new Padding(10, 5, 0, 0),
                Height = 32,
                Text = rows.Rows.Count == 0 ? "No lighting activity for this selection." : "Latest saved activity · up to 100 entries"
            });
            dialog.ShowDialog(FindForm());
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex) when (ex is SqlException or InvalidOperationException)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            if (Active)
                SetStatus("Could not load lighting activity.");
        }
        finally
        {
            openingActivity = false;
            if (Active)
                UpdateAvailability();
        }
    }

    private void Render()
    {
        var visible = snapshot.Devices.Where(item => SelectedRoom is null || SelectedRoom == item.RoomId).ToList();
        var visibleIds = visible.Select(item => item.Id).ToHashSet();
        SuspendLayout();
        try
        {
            visibleCards.Clear();
            foreach (var card in cards.Values)
            {
                if (card.Tag is int id && !visibleIds.Contains(id))
                    card.Hide();
            }

            foreach (var item in visible)
            {
                if (!cards.TryGetValue(item.Id, out var card))
                {
                    card = new LightingCardUserControl { Size = templates[0].Size, Tag = item.Id };
                    card.ChangeRequested += RequestChange;
                    cards.Add(item.Id, card);
                    Controls.Add(card);
                }
                var image = RoomImage(item.RoomType);
                if (card.RoomImage != image)
                    card.RoomImage = image;
                card.BindDevice(item, busy);
                card.Show();
                visibleCards.Add(card);
            }

            systemOverview.RefreshDevices(visible);
            ShowVisualization(visible);
            lblSystemOnline.Text = "Lighting devices";
            lblSystemOnlineSub.Text = $"{snapshot.Devices.Count(item => item.Online)} online";
            lblConnected.Text = $"{snapshot.Devices.Count} lights";
            SetStatus(!Active ? "Sign in to view your lights." :
                !loaded ? "Loading lights…" : visible.Count == 0 ? "No lighting devices found." : "");
            UpdateAvailability();
            ArrangeContent();
        }
        finally { ResumeLayout(true); }
    }

    private void ShowVisualization(List<LightingDevice> devices)
    {
        var groups = devices.GroupBy(item => item.RoomId).ToArray();
        var rooms = groups.Select(group =>
        {
            var sample = group.First();
            return new RoomData(sample.Room, "", (int)Math.Round(group.Average(item => item.Brightness)),
                group.Any(item => item.On), false) { LightColor = ColorTranslator.FromHtml(sample.Color) };
        }).ToArray();
        var indexes = groups.Select((group, index) => (group.Key, index)).ToDictionary(item => item.Key, item => item.index);
        var levels = new int[rooms.Length];
        var history = new List<int[]>();
        foreach (var sample in snapshot.History.AsEnumerable().Reverse())
        {
            if (indexes.TryGetValue(sample.RoomId, out int index))
            {
                levels[index] = sample.Brightness;
                history.Add((int[])levels.Clone());
            }
        }
        visualizationPanel.ShowSnapshot(rooms, history);
        var colors = devices.Where(item => item.SupportsColor).Select(item => item.Color).Distinct().ToArray();
        colorControl.ShowColor(colors.Length == 1 ? ColorTranslator.FromHtml(colors[0]) : AppColors.PrimaryPurple,
            colors.Length == 1 ? colors[0] : colors.Length == 0 ? "No color lights" : "Mixed colors");
    }

    private Image RoomImage(string roomType) => (roomType.Trim().ToLowerInvariant() switch
    {
        "bedroom" => templates[1],
        "kitchen" => templates[2],
        "bathroom" => templates[3],
        _ => templates[0]
    }).RoomImage;

    private void UpdateAvailability()
    {
        bool ready = Active && !busy;
        var room = SelectedRoom;
        quickActions.Enabled = ready && snapshot.Devices.Any(item => item.Online);
        colorControl.Enabled = ready && snapshot.Devices.Any(item =>
            item.Online && item.SupportsColor && (room is null || item.RoomId == room));
        roomOn.Enabled = roomOff.Enabled = ready && room.HasValue &&
            snapshot.Devices.Any(item => item.RoomId == room && item.Online);
        roomFilter.Enabled = ready && roomFilter.Items.Count > 0;
        activity.Enabled = ready && loaded && !openingActivity;
        foreach (var item in snapshot.Devices)
        {
            if (cards.TryGetValue(item.Id, out var card))
                card.BindDevice(item, !ready);
        }
    }

    private bool arranging;
    private void ArrangeContent()
    {
        if (arranging || templates.Length == 0)
            return;
        arranging = true;
        SuspendLayout();
        try
        {
            int available = Math.Max(475, ClientSize.Width - 54);
            int headerBottom = 112;
            if (available < 1280)
            {
                pnlSystemOnline.Location = new Point(27, 109);
                pnlTime.Location = new Point(235, 109);
                pnlConnected.Location = new Point(443, 109);
                headerBottom = 194;
            }
            else
            {
                pnlSystemOnline.Location = new Point(688, 27);
                pnlTime.Location = new Point(896, 27);
                pnlConnected.Location = new Point(1104, 27);
            }
            toolbar.SetBounds(27, headerBottom, available, available < 640 ? 76 : 40);
            status.SetBounds(27, toolbar.Bottom, available, 26);
            int y = status.Bottom + 8;
            int columns = Math.Clamp((available + 20) / 324, 1, 4);
            for (int i = 0; i < visibleCards.Count; i++)
                visibleCards[i].Location = new Point(27 + i % columns * 324, y + i / columns * 508);
            y += ((visibleCards.Count + columns - 1) / columns) * 508;
            int x = 27;
            foreach (Control section in new Control[] { colorControl, quickActions, systemOverview })
            {
                if (x != 27 && x + section.Width > 27 + available)
                {
                    x = 27;
                    y += 300;
                }
                section.Location = new Point(x, y);
                x += section.Width + 20;
            }
            visualizationPanel.SetBounds(27, y + 300, available, 480);
            Height = visualizationPanel.Bottom + 30;
        }
        finally
        {
            ResumeLayout(true);
            arranging = false;
        }
    }

    private void SetStatus(string value)
    {
        if (status.Text != value)
            status.Text = value;
    }

    private void UpdateClock()
    {
        lblTime.Text = DateTime.Now.ToString("h:mm tt", CultureInfo.InvariantCulture);
        lblDate.Text = DateTime.Now.ToString("MMM d, yyyy", CultureInfo.InvariantCulture);
    }

    private void timerClock_Tick(object sender, EventArgs e) => UpdateClock();
}
```

### `UserControls/LightingDashboardUserControl.Designer.cs`

```csharp
namespace WinFormsApp2.UserControls
{
    partial class LightingDashboardUserControl
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Component Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            components = new System.ComponentModel.Container();
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(LightingDashboardUserControl));
            pnlTitleIcon = new WinFormsApp2.Controls.RoundedPanel();
            lblTitleIcon = new Label();
            lblTitle = new Label();
            lblSubtitle = new Label();
            pnlSystemOnline = new WinFormsApp2.Controls.RoundedPanel();
            lblOnlineDot = new Label();
            lblSystemOnline = new Label();
            lblSystemOnlineSub = new Label();
            pnlTime = new WinFormsApp2.Controls.RoundedPanel();
            lblClockIcon = new Label();
            lblTime = new Label();
            lblDate = new Label();
            pnlConnected = new WinFormsApp2.Controls.RoundedPanel();
            lblHomeIcon = new Label();
            lblSmartHome = new Label();
            lblConnected = new Label();
            cardLivingRoom = new LightingCardUserControl();
            cardBedroom = new LightingCardUserControl();
            cardKitchen = new LightingCardUserControl();
            cardBathroom = new LightingCardUserControl();
            colorControl = new ColorControlUserControl();
            quickActions = new QuickActionsUserControl();
            systemOverview = new SystemOverviewUserControl();
            timerClock = new System.Windows.Forms.Timer(components);
            pnlTitleIcon.SuspendLayout();
            pnlSystemOnline.SuspendLayout();
            pnlTime.SuspendLayout();
            pnlConnected.SuspendLayout();
            SuspendLayout();
            // 
            // pnlTitleIcon
            // 
            pnlTitleIcon.BackColor = Color.Transparent;
            pnlTitleIcon.BorderColor = Color.FromArgb(168, 85, 247);
            pnlTitleIcon.BorderRadius = 14;
            pnlTitleIcon.BorderThickness = 1F;
            pnlTitleIcon.Controls.Add(lblTitleIcon);
            pnlTitleIcon.FillColor = Color.FromArgb(27, 21, 56);
            pnlTitleIcon.Location = new Point(27, 24);
            pnlTitleIcon.Margin = new Padding(3, 4, 3, 4);
            pnlTitleIcon.Name = "pnlTitleIcon";
            pnlTitleIcon.Padding = new Padding(12);
            pnlTitleIcon.Size = new Size(66, 77);
            pnlTitleIcon.TabIndex = 0;
            // 
            // lblTitleIcon
            // 
            lblTitleIcon.AutoSize = true;
            lblTitleIcon.BackColor = Color.Transparent;
            lblTitleIcon.Font = new Font("Segoe MDL2 Assets", 22F);
            lblTitleIcon.ForeColor = Color.FromArgb(192, 132, 252);
            lblTitleIcon.Location = new Point(14, 17);
            lblTitleIcon.Name = "lblTitleIcon";
            lblTitleIcon.Size = new Size(54, 37);
            lblTitleIcon.TabIndex = 0;
            lblTitleIcon.Text = "";
            lblTitleIcon.UseMnemonic = false;
            // 
            // lblTitle
            // 
            lblTitle.AutoSize = true;
            lblTitle.BackColor = Color.Transparent;
            lblTitle.Font = new Font("Segoe UI", 20F, FontStyle.Bold);
            lblTitle.ForeColor = Color.FromArgb(248, 250, 252);
            lblTitle.Location = new Point(107, 19);
            lblTitle.Name = "lblTitle";
            lblTitle.Size = new Size(275, 46);
            lblTitle.TabIndex = 1;
            lblTitle.Text = "Lighting System";
            lblTitle.UseMnemonic = false;
            // 
            // lblSubtitle
            // 
            lblSubtitle.AutoSize = true;
            lblSubtitle.BackColor = Color.Transparent;
            lblSubtitle.Font = new Font("Segoe UI", 10F);
            lblSubtitle.ForeColor = Color.FromArgb(165, 161, 194);
            lblSubtitle.Location = new Point(111, 72);
            lblSubtitle.Name = "lblSubtitle";
            lblSubtitle.Size = new Size(294, 23);
            lblSubtitle.TabIndex = 2;
            lblSubtitle.Text = "Control your home lighting with ease";
            lblSubtitle.UseMnemonic = false;
            // 
            // pnlSystemOnline
            // 
            pnlSystemOnline.BackColor = Color.Transparent;
            pnlSystemOnline.BorderColor = Color.FromArgb(56, 43, 99);
            pnlSystemOnline.BorderRadius = 14;
            pnlSystemOnline.BorderThickness = 1F;
            pnlSystemOnline.Controls.Add(lblOnlineDot);
            pnlSystemOnline.Controls.Add(lblSystemOnline);
            pnlSystemOnline.Controls.Add(lblSystemOnlineSub);
            pnlSystemOnline.FillColor = Color.FromArgb(27, 21, 56);
            pnlSystemOnline.Location = new Point(688, 27);
            pnlSystemOnline.Margin = new Padding(3, 4, 3, 4);
            pnlSystemOnline.Name = "pnlSystemOnline";
            pnlSystemOnline.Padding = new Padding(12);
            pnlSystemOnline.Size = new Size(194, 75);
            pnlSystemOnline.TabIndex = 3;
            // 
            // lblOnlineDot
            // 
            lblOnlineDot.AutoSize = true;
            lblOnlineDot.BackColor = Color.Transparent;
            lblOnlineDot.Font = new Font("Segoe UI", 10F);
            lblOnlineDot.ForeColor = Color.FromArgb(34, 230, 168);
            lblOnlineDot.Location = new Point(14, 23);
            lblOnlineDot.Name = "lblOnlineDot";
            lblOnlineDot.Size = new Size(20, 23);
            lblOnlineDot.TabIndex = 0;
            lblOnlineDot.Text = "●";
            lblOnlineDot.UseMnemonic = false;
            // 
            // lblSystemOnline
            // 
            lblSystemOnline.AutoSize = true;
            lblSystemOnline.BackColor = Color.Transparent;
            lblSystemOnline.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
            lblSystemOnline.ForeColor = Color.FromArgb(248, 250, 252);
            lblSystemOnline.Location = new Point(37, 11);
            lblSystemOnline.Name = "lblSystemOnline";
            lblSystemOnline.Size = new Size(125, 23);
            lblSystemOnline.TabIndex = 1;
            lblSystemOnline.Text = "System Online";
            lblSystemOnline.UseMnemonic = false;
            // 
            // lblSystemOnlineSub
            // 
            lblSystemOnlineSub.AutoSize = true;
            lblSystemOnlineSub.BackColor = Color.Transparent;
            lblSystemOnlineSub.Font = new Font("Segoe UI", 8.5F);
            lblSystemOnlineSub.ForeColor = Color.FromArgb(165, 161, 194);
            lblSystemOnlineSub.Location = new Point(38, 40);
            lblSystemOnlineSub.Name = "lblSystemOnlineSub";
            lblSystemOnlineSub.Size = new Size(125, 20);
            lblSystemOnlineSub.TabIndex = 2;
            lblSystemOnlineSub.Text = "All systems active";
            lblSystemOnlineSub.UseMnemonic = false;
            // 
            // pnlTime
            // 
            pnlTime.BackColor = Color.Transparent;
            pnlTime.BorderColor = Color.FromArgb(56, 43, 99);
            pnlTime.BorderRadius = 14;
            pnlTime.BorderThickness = 1F;
            pnlTime.Controls.Add(lblClockIcon);
            pnlTime.Controls.Add(lblTime);
            pnlTime.Controls.Add(lblDate);
            pnlTime.FillColor = Color.FromArgb(27, 21, 56);
            pnlTime.Location = new Point(896, 27);
            pnlTime.Margin = new Padding(3, 4, 3, 4);
            pnlTime.Name = "pnlTime";
            pnlTime.Padding = new Padding(12);
            pnlTime.Size = new Size(194, 75);
            pnlTime.TabIndex = 4;
            // 
            // lblClockIcon
            // 
            lblClockIcon.AutoSize = true;
            lblClockIcon.BackColor = Color.Transparent;
            lblClockIcon.Font = new Font("Segoe MDL2 Assets", 16F);
            lblClockIcon.ForeColor = Color.FromArgb(192, 132, 252);
            lblClockIcon.Location = new Point(14, 21);
            lblClockIcon.Name = "lblClockIcon";
            lblClockIcon.Size = new Size(39, 27);
            lblClockIcon.TabIndex = 0;
            lblClockIcon.Text = "";
            lblClockIcon.UseMnemonic = false;
            // 
            // lblTime
            // 
            lblTime.AutoSize = true;
            lblTime.BackColor = Color.Transparent;
            lblTime.Font = new Font("Segoe UI", 11F, FontStyle.Bold);
            lblTime.ForeColor = Color.FromArgb(248, 250, 252);
            lblTime.Location = new Point(50, 9);
            lblTime.Name = "lblTime";
            lblTime.Size = new Size(85, 25);
            lblTime.TabIndex = 1;
            lblTime.Text = "4:36 PM";
            lblTime.UseMnemonic = false;
            // 
            // lblDate
            // 
            lblDate.AutoSize = true;
            lblDate.BackColor = Color.Transparent;
            lblDate.Font = new Font("Segoe UI", 8.5F);
            lblDate.ForeColor = Color.FromArgb(165, 161, 194);
            lblDate.Location = new Point(51, 41);
            lblDate.Name = "lblDate";
            lblDate.Size = new Size(87, 20);
            lblDate.TabIndex = 2;
            lblDate.Text = "Nov 4, 2026";
            lblDate.UseMnemonic = false;
            // 
            // pnlConnected
            // 
            pnlConnected.BackColor = Color.Transparent;
            pnlConnected.BorderColor = Color.FromArgb(56, 43, 99);
            pnlConnected.BorderRadius = 14;
            pnlConnected.BorderThickness = 1F;
            pnlConnected.Controls.Add(lblHomeIcon);
            pnlConnected.Controls.Add(lblSmartHome);
            pnlConnected.Controls.Add(lblConnected);
            pnlConnected.FillColor = Color.FromArgb(27, 21, 56);
            pnlConnected.Location = new Point(1104, 27);
            pnlConnected.Margin = new Padding(3, 4, 3, 4);
            pnlConnected.Name = "pnlConnected";
            pnlConnected.Padding = new Padding(12);
            pnlConnected.Size = new Size(206, 75);
            pnlConnected.TabIndex = 5;
            // 
            // lblHomeIcon
            // 
            lblHomeIcon.AutoSize = true;
            lblHomeIcon.BackColor = Color.Transparent;
            lblHomeIcon.Font = new Font("Segoe MDL2 Assets", 16F);
            lblHomeIcon.ForeColor = Color.FromArgb(192, 132, 252);
            lblHomeIcon.Location = new Point(14, 21);
            lblHomeIcon.Name = "lblHomeIcon";
            lblHomeIcon.Size = new Size(39, 27);
            lblHomeIcon.TabIndex = 0;
            lblHomeIcon.Text = "";
            lblHomeIcon.UseMnemonic = false;
            // 
            // lblSmartHome
            // 
            lblSmartHome.AutoSize = true;
            lblSmartHome.BackColor = Color.Transparent;
            lblSmartHome.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
            lblSmartHome.ForeColor = Color.FromArgb(248, 250, 252);
            lblSmartHome.Location = new Point(50, 11);
            lblSmartHome.Name = "lblSmartHome";
            lblSmartHome.Size = new Size(112, 23);
            lblSmartHome.TabIndex = 1;
            lblSmartHome.Text = "Smart Home";
            lblSmartHome.UseMnemonic = false;
            // 
            // lblConnected
            // 
            lblConnected.AutoSize = true;
            lblConnected.BackColor = Color.Transparent;
            lblConnected.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            lblConnected.ForeColor = Color.FromArgb(34, 230, 168);
            lblConnected.Location = new Point(51, 40);
            lblConnected.Name = "lblConnected";
            lblConnected.Size = new Size(83, 20);
            lblConnected.TabIndex = 2;
            lblConnected.Text = "Connected";
            lblConnected.UseMnemonic = false;
            // 
            // cardLivingRoom
            // 
            cardLivingRoom.BackColor = Color.FromArgb(9, 8, 23);
            cardLivingRoom.Brightness = 75;
            cardLivingRoom.IsFavorite = true;
            cardLivingRoom.LightsOn = true;
            cardLivingRoom.Location = new Point(27, 128);
            cardLivingRoom.Margin = new Padding(3, 5, 3, 5);
            cardLivingRoom.Name = "cardLivingRoom";
            cardLivingRoom.Room = null;
            cardLivingRoom.RoomIcon = "";
            cardLivingRoom.RoomImage = (Image)resources.GetObject("cardLivingRoom.RoomImage");
            cardLivingRoom.RoomName = "Living Room";
            cardLivingRoom.RoomSubtitle = "Relax & Enjoy";
            cardLivingRoom.Size = new Size(304, 488);
            cardLivingRoom.TabIndex = 6;
            // 
            // cardBedroom
            // 
            cardBedroom.BackColor = Color.FromArgb(9, 8, 23);
            cardBedroom.Brightness = 60;
            cardBedroom.IsFavorite = true;
            cardBedroom.LightsOn = true;
            cardBedroom.Location = new Point(352, 128);
            cardBedroom.Margin = new Padding(3, 5, 3, 5);
            cardBedroom.Name = "cardBedroom";
            cardBedroom.Room = null;
            cardBedroom.RoomIcon = "";
            cardBedroom.RoomImage = (Image)resources.GetObject("cardBedroom.RoomImage");
            cardBedroom.RoomName = "Bedroom";
            cardBedroom.RoomSubtitle = "Sleep in Comfort";
            cardBedroom.Size = new Size(304, 488);
            cardBedroom.TabIndex = 7;
            // 
            // cardKitchen
            // 
            cardKitchen.BackColor = Color.FromArgb(9, 8, 23);
            cardKitchen.Brightness = 80;
            cardKitchen.IsFavorite = true;
            cardKitchen.LightsOn = true;
            cardKitchen.Location = new Point(677, 128);
            cardKitchen.Margin = new Padding(3, 5, 3, 5);
            cardKitchen.Name = "cardKitchen";
            cardKitchen.Room = null;
            cardKitchen.RoomIcon = "";
            cardKitchen.RoomImage = (Image)resources.GetObject("cardKitchen.RoomImage");
            cardKitchen.RoomName = "Kitchen";
            cardKitchen.RoomSubtitle = "Cook with Clarity";
            cardKitchen.Size = new Size(304, 488);
            cardKitchen.TabIndex = 8;
            // 
            // cardBathroom
            // 
            cardBathroom.BackColor = Color.FromArgb(9, 8, 23);
            cardBathroom.Brightness = 0;
            cardBathroom.IsFavorite = false;
            cardBathroom.LightsOn = false;
            cardBathroom.Location = new Point(1001, 128);
            cardBathroom.Margin = new Padding(3, 5, 3, 5);
            cardBathroom.Name = "cardBathroom";
            cardBathroom.Room = null;
            cardBathroom.RoomIcon = "";
            cardBathroom.RoomImage = (Image)resources.GetObject("cardBathroom.RoomImage");
            cardBathroom.RoomName = "Bathroom";
            cardBathroom.RoomSubtitle = "Fresh & Bright";
            cardBathroom.Size = new Size(304, 488);
            cardBathroom.TabIndex = 9;
            // 
            // colorControl
            // 
            colorControl.BackColor = Color.FromArgb(9, 8, 23);
            colorControl.Location = new Point(27, 640);
            colorControl.Margin = new Padding(3, 5, 3, 5);
            colorControl.Name = "colorControl";
            colorControl.Size = new Size(395, 280);
            colorControl.TabIndex = 10;
            // 
            // quickActions
            // 
            quickActions.BackColor = Color.FromArgb(9, 8, 23);
            quickActions.Location = new Point(443, 640);
            quickActions.Margin = new Padding(3, 5, 3, 5);
            quickActions.Name = "quickActions";
            quickActions.Size = new Size(466, 280);
            quickActions.TabIndex = 11;
            // 
            // systemOverview
            // 
            systemOverview.BackColor = Color.FromArgb(9, 8, 23);
            systemOverview.Location = new Point(930, 640);
            systemOverview.Margin = new Padding(3, 5, 3, 5);
            systemOverview.Name = "systemOverview";
            systemOverview.Size = new Size(379, 280);
            systemOverview.TabIndex = 12;
            // 
            // timerClock
            // 
            timerClock.Interval = 1000;
            timerClock.Tick += timerClock_Tick;
            // 
            // visualizationPanel
            // 
            visualizationPanel = new WinFormsApp2.UserControls.LightingVisualizationControl();
            visualizationPanel.BackColor = Color.FromArgb(9, 8, 23);
            visualizationPanel.Location = new Point(27, 940);
            visualizationPanel.Margin = new Padding(3, 5, 3, 5);
            visualizationPanel.Name = "visualizationPanel";
            visualizationPanel.Size = new Size(1300, 480);
            visualizationPanel.TabIndex = 13;
            // 
            // LightingDashboardUserControl
            // 
            AutoScaleDimensions = new SizeF(8F, 20F);
            AutoScaleMode = AutoScaleMode.Font;
            BackColor = Color.FromArgb(9, 8, 23);
            Controls.Add(pnlTitleIcon);
            Controls.Add(lblTitle);
            Controls.Add(lblSubtitle);
            Controls.Add(pnlSystemOnline);
            Controls.Add(pnlTime);
            Controls.Add(pnlConnected);
            Controls.Add(cardLivingRoom);
            Controls.Add(cardBedroom);
            Controls.Add(cardKitchen);
            Controls.Add(cardBathroom);
            Controls.Add(colorControl);
            Controls.Add(quickActions);
            Controls.Add(systemOverview);
            Controls.Add(visualizationPanel);
            Margin = new Padding(3, 4, 3, 4);
            Name = "LightingDashboardUserControl";
            Size = new Size(1603, 1450);
            pnlTitleIcon.ResumeLayout(false);
            pnlTitleIcon.PerformLayout();
            pnlSystemOnline.ResumeLayout(false);
            pnlSystemOnline.PerformLayout();
            pnlTime.ResumeLayout(false);
            pnlTime.PerformLayout();
            pnlConnected.ResumeLayout(false);
            pnlConnected.PerformLayout();
            ResumeLayout(false);
            PerformLayout();

        }

        #endregion

        private WinFormsApp2.Controls.RoundedPanel pnlTitleIcon;
        private System.Windows.Forms.Label lblTitleIcon;
        private System.Windows.Forms.Label lblTitle;
        private System.Windows.Forms.Label lblSubtitle;
        private WinFormsApp2.Controls.RoundedPanel pnlSystemOnline;
        private System.Windows.Forms.Label lblOnlineDot;
        private System.Windows.Forms.Label lblSystemOnline;
        private System.Windows.Forms.Label lblSystemOnlineSub;
        private WinFormsApp2.Controls.RoundedPanel pnlTime;
        private System.Windows.Forms.Label lblClockIcon;
        private System.Windows.Forms.Label lblTime;
        private System.Windows.Forms.Label lblDate;
        private WinFormsApp2.Controls.RoundedPanel pnlConnected;
        private System.Windows.Forms.Label lblHomeIcon;
        private System.Windows.Forms.Label lblSmartHome;
        private System.Windows.Forms.Label lblConnected;
        private WinFormsApp2.UserControls.LightingCardUserControl cardLivingRoom;
        private WinFormsApp2.UserControls.LightingCardUserControl cardBedroom;
        private WinFormsApp2.UserControls.LightingCardUserControl cardKitchen;
        private WinFormsApp2.UserControls.LightingCardUserControl cardBathroom;
        private WinFormsApp2.UserControls.ColorControlUserControl colorControl;
        private WinFormsApp2.UserControls.QuickActionsUserControl quickActions;
        private WinFormsApp2.UserControls.SystemOverviewUserControl systemOverview;
        private WinFormsApp2.UserControls.LightingVisualizationControl visualizationPanel;
        private System.Windows.Forms.Timer timerClock;
    }
}
```

### `UserControls/LightingCardUserControl.cs`

```csharp
using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using WinFormsApp2.classes;
using WinFormsApp2.Forms;


namespace WinFormsApp2.UserControls
{
    // One room card on the Lighting dashboard.
    // The properties below (RoomName, RoomImage, Brightness, ...) can be changed
    // in the Properties window when the card is selected in the Designer.
    public partial class LightingCardUserControl : UserControl
    {
        private string roomName = "Living Room";
        private string roomSubtitle = "Relax & Enjoy";
        private string roomIcon = "\uE7F4";
        private bool isFavorite = true;
        private bool lightsOn = true;
        private int brightness = 75;
        private Color lightColor = AppColors.AccentPurple;
        private LightingDevice? device;
        private readonly System.Windows.Forms.Timer brightnessDelay = new() { Interval = 350 };
        internal event Action<LightingChange>? ChangeRequested;
        internal bool HasBrightnessPreview => brightnessDelay.Enabled || trackBrightness.Capture;

        public LightingCardUserControl()
        {
            InitializeComponent();
            DoubleBuffered = true;
            brightnessDelay.Tick += (_, _) =>
            {
                if (!trackBrightness.Capture)
                    CommitBrightness();
            };
            Disposed += (_, _) => brightnessDelay.Dispose();
        }

        internal void BindDevice(LightingDevice item, bool busy)
        {
            bool changed = device != item;
            device = item;
            btnToggle.Enabled = trackBrightness.Enabled = btnSettings.Enabled = item.Online && !busy;
            lblFavorite.Enabled = item.Online && !busy;
            if (!changed || HasBrightnessPreview)
                return;
            roomName = item.Name;
            roomSubtitle = item.Room;
            lblRoomName.AutoSize = lblRoomSubtitle.AutoSize = false;
            lblRoomName.Width = lblRoomSubtitle.Width = 235;
            lblRoomName.Height = 32;
            lblRoomSubtitle.Height = 22;
            lblRoomName.AutoEllipsis = lblRoomSubtitle.AutoEllipsis = true;
            lblOnline.Text = item.Online ? "Online" : "Offline";
            lblOnline.ForeColor = item.Online ? AppColors.OnlineGreen : AppColors.SecondaryText;
            isFavorite = item.Favorite;
            lightsOn = item.On;
            brightness = item.Brightness;
            lightColor = ColorTranslator.FromHtml(item.Color);
            UpdateView();
        }

        internal void RestoreDevice(LightingDevice item)
        {
            device = null;
            BindDevice(item, false);
        }

        private void CommitBrightness()
        {
            brightnessDelay.Stop();
            if (device is { Online: true } item)
                ChangeRequested?.Invoke(new(LightingAction.Brightness, item.Id, Brightness: trackBrightness.Value));
        }

        // The room that this card controls (set by the dashboard at runtime)
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public RoomData Room { get; set; }

        [Category("SmartHome")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public string RoomName
        {
            get { return roomName; }
            set { roomName = value; UpdateView(); }
        }

        [Category("SmartHome")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public string RoomSubtitle
        {
            get { return roomSubtitle; }
            set { roomSubtitle = value; UpdateView(); }
        }

        [Category("SmartHome")]
        [Description("Icon character from the 'Segoe MDL2 Assets' font")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public string RoomIcon
        {
            get { return roomIcon; }
            set { roomIcon = value; UpdateView(); }
        }

        [Category("SmartHome")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public Image RoomImage
        {
            get { return picRoom.Image; }
            set { picRoom.Image = value; }
        }

        [Category("SmartHome")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public bool IsFavorite
        {
            get { return isFavorite; }
            set { isFavorite = value; UpdateView(); }
        }

        [Category("SmartHome")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public bool LightsOn
        {
            get { return lightsOn; }
            set { lightsOn = value; UpdateView(); }
        }

        [Category("SmartHome")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public int Brightness
        {
            get { return brightness; }
            set { brightness = Math.Max(0, Math.Min(100, value)); UpdateView(); }
        }

        // Copies the values of the Room object into the card
        public void RefreshFromRoom()
        {
            if (Room == null) return;

            roomName = Room.Name;
            roomSubtitle = Room.Subtitle;
            isFavorite = Room.IsFavorite;
            lightsOn = Room.IsOn;
            brightness = Room.Brightness;
            lightColor = Room.LightColor;
            UpdateView();
        }

        // Updates all labels, the track bar and the buttons
        private void UpdateView()
        {
            lblRoomName.Text = roomName;
            lblRoomSubtitle.Text = roomSubtitle;
            lblRoomIcon.Text = roomIcon;

            lblFavorite.Text = isFavorite ? "\uE735" : "\uE734";   // filled / empty star
            lblFavorite.ForeColor = isFavorite ? AppColors.FavoriteYellow : AppColors.SecondaryText;

            trackBrightness.Value = brightness;
            lblBrightnessValue.Text = brightness + "%";

            if (lightsOn)
            {
                lblLightStatus.Text = "Lights On";
                lblLightStatus.ForeColor = lightColor;
                lblBulbIcon.ForeColor = lightColor;
                btnToggle.Text = "Turn Off";
                btnToggle.BackColor = AppColors.PrimaryPurple;
                btnToggle.ForeColor = Color.FromArgb(248, 250, 252);
                btnToggle.FlatAppearance.BorderSize = 0;
            }
            else
            {
                lblLightStatus.Text = "Lights Off";
                lblLightStatus.ForeColor = AppColors.SecondaryText;
                lblBulbIcon.ForeColor = AppColors.SecondaryText;
                btnToggle.Text = "Turn On";
                btnToggle.BackColor = Color.FromArgb(27, 21, 56);
                btnToggle.ForeColor = Color.FromArgb(216, 204, 255);
                btnToggle.FlatAppearance.BorderSize = 1;
                btnToggle.FlatAppearance.BorderColor = AppColors.PrimaryPurple;
            }
        }

        private void trackBrightness_Scroll(object sender, EventArgs e)
        {
            if (device is not null)
            {
                lblBrightnessValue.Text = trackBrightness.Value + "%";
                brightnessDelay.Stop();
                brightnessDelay.Start();
                return;
            }
            if (Room != null)
            {
                Room.SetBrightness(trackBrightness.Value);
                RefreshFromRoom();
                AppData.NotifyDataChanged();
            }
            else
            {
                brightness = trackBrightness.Value;
                lightsOn = brightness > 0;
                UpdateView();
            }
        }

        private void btnToggle_Click(object sender, EventArgs e)
        {
            if (device is { } item)
            {
                brightnessDelay.Stop();
                ChangeRequested?.Invoke(new(LightingAction.Power, item.Id, On: !item.On, ExpectedPower: item.On));
                return;
            }
            if (Room == null) return;

            if (Room.IsOn)
            {
                Room.TurnOff();
            }
            else
            {
                Room.TurnOn();
            }
            RefreshFromRoom();
            AppData.NotifyDataChanged();
        }

        private void btnSettings_Click(object sender, EventArgs e)
        {
            if (device is { } item)
            {
                using var editor = new RoomSettingsForm();
                var draft = new RoomData(item.Name, item.Room, item.Brightness, item.On, item.Favorite)
                {
                    LightColor = lightColor
                };
                editor.LoadDevice(draft, item.SupportsColor);
                if (editor.ShowDialog(FindForm()) == DialogResult.OK)
                {
                    var color = item.SupportsColor ? $"#{draft.LightColor.R:X2}{draft.LightColor.G:X2}{draft.LightColor.B:X2}" : null;
                    ChangeRequested?.Invoke(new(LightingAction.Settings, item.Id, Brightness: draft.Brightness, Color: color));
                }
                return;
            }
            if (Room == null) return;

            using (RoomSettingsForm settingsForm = new RoomSettingsForm())
            {
                settingsForm.LoadRoom(Room);
                if (settingsForm.ShowDialog(FindForm()) == DialogResult.OK)
                {
                    AppData.NotifyDataChanged();
                }
            }
        }

        private void lblFavorite_Click(object sender, EventArgs e)
        {
            if (device is { } item)
            {
                ChangeRequested?.Invoke(new(LightingAction.Favorite, item.Id));
                return;
            }
            if (Room != null)
            {
                Room.IsFavorite = !Room.IsFavorite;
            }
            IsFavorite = !IsFavorite;
        }

        private void pnlCard_Paint(object sender, PaintEventArgs e)
        {

        }
    }
}
```

### `UserControls/LightingCardUserControl.Designer.cs`

```csharp
namespace WinFormsApp2.UserControls
{
    partial class LightingCardUserControl
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Component Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(LightingCardUserControl));
            pnlCard = new WinFormsApp2.Controls.RoundedPanel();
            lblOnline = new Label();
            lblFavorite = new Label();
            picRoom = new PictureBox();
            lblRoomIcon = new Label();
            lblRoomName = new Label();
            lblRoomSubtitle = new Label();
            lblBulbIcon = new Label();
            lblLightStatus = new Label();
            lblSunIcon = new Label();
            lblBrightness = new Label();
            lblBrightnessValue = new Label();
            trackBrightness = new WinFormsApp2.Controls.ModernSlider();
            btnToggle = new Button();
            btnSettings = new Button();
            pnlCard.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)picRoom).BeginInit();
            ((System.ComponentModel.ISupportInitialize)trackBrightness).BeginInit();
            SuspendLayout();
            // 
            // pnlCard
            // 
            pnlCard.BackColor = Color.Transparent;
            pnlCard.BorderColor = Color.FromArgb(56, 43, 99);
            pnlCard.BorderRadius = 16;
            pnlCard.BorderThickness = 1F;
            pnlCard.Controls.Add(lblOnline);
            pnlCard.Controls.Add(lblFavorite);
            pnlCard.Controls.Add(picRoom);
            pnlCard.Controls.Add(lblRoomIcon);
            pnlCard.Controls.Add(lblRoomName);
            pnlCard.Controls.Add(lblRoomSubtitle);
            pnlCard.Controls.Add(lblBulbIcon);
            pnlCard.Controls.Add(lblLightStatus);
            pnlCard.Controls.Add(lblSunIcon);
            pnlCard.Controls.Add(lblBrightness);
            pnlCard.Controls.Add(lblBrightnessValue);
            pnlCard.Controls.Add(trackBrightness);
            pnlCard.Controls.Add(btnToggle);
            pnlCard.Controls.Add(btnSettings);
            pnlCard.Dock = DockStyle.Fill;
            pnlCard.FillColor = Color.FromArgb(27, 21, 56);
            pnlCard.Location = new Point(0, 0);
            pnlCard.Margin = new Padding(3, 4, 3, 4);
            pnlCard.Name = "pnlCard";
            pnlCard.Padding = new Padding(12);
            pnlCard.Size = new Size(405, 488);
            pnlCard.TabIndex = 0;
            pnlCard.Paint += pnlCard_Paint;
            // 
            // lblOnline
            // 
            lblOnline.AutoSize = true;
            lblOnline.BackColor = Color.FromArgb(21, 17, 46);
            lblOnline.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            lblOnline.ForeColor = Color.FromArgb(34, 230, 168);
            lblOnline.Location = new Point(14, 16);
            lblOnline.Name = "lblOnline";
            lblOnline.Size = new Size(67, 20);
            lblOnline.TabIndex = 0;
            lblOnline.Text = "● Online";
            lblOnline.UseMnemonic = false;
            // 
            // lblFavorite
            // 
            lblFavorite.AutoSize = true;
            lblFavorite.BackColor = Color.Transparent;
            lblFavorite.Cursor = Cursors.Hand;
            lblFavorite.Font = new Font("Segoe MDL2 Assets", 13F);
            lblFavorite.ForeColor = Color.FromArgb(250, 204, 21);
            lblFavorite.Location = new Point(265, 16);
            lblFavorite.Name = "lblFavorite";
            lblFavorite.Size = new Size(32, 22);
            lblFavorite.TabIndex = 1;
            lblFavorite.Text = "";
            lblFavorite.UseMnemonic = false;
            lblFavorite.Click += lblFavorite_Click;
            // 
            // picRoom
            // 
            picRoom.BackColor = Color.FromArgb(21, 17, 46);
            picRoom.Image = (Image)resources.GetObject("picRoom.Image");
            picRoom.Location = new Point(1, 1);
            picRoom.Margin = new Padding(3, 4, 3, 4);
            picRoom.Name = "picRoom";
            picRoom.Size = new Size(302, 200);
            picRoom.SizeMode = PictureBoxSizeMode.StretchImage;
            picRoom.TabIndex = 2;
            picRoom.TabStop = false;
            // 
            // lblRoomIcon
            // 
            lblRoomIcon.AutoSize = true;
            lblRoomIcon.BackColor = Color.Transparent;
            lblRoomIcon.Font = new Font("Segoe MDL2 Assets", 15F);
            lblRoomIcon.ForeColor = Color.FromArgb(192, 132, 252);
            lblRoomIcon.Location = new Point(18, 221);
            lblRoomIcon.Name = "lblRoomIcon";
            lblRoomIcon.Size = new Size(37, 25);
            lblRoomIcon.TabIndex = 3;
            lblRoomIcon.Text = "";
            lblRoomIcon.UseMnemonic = false;
            // 
            // lblRoomName
            // 
            lblRoomName.AutoSize = true;
            lblRoomName.BackColor = Color.Transparent;
            lblRoomName.Font = new Font("Segoe UI", 13F, FontStyle.Bold);
            lblRoomName.ForeColor = Color.FromArgb(248, 250, 252);
            lblRoomName.Location = new Point(53, 213);
            lblRoomName.Name = "lblRoomName";
            lblRoomName.Size = new Size(140, 30);
            lblRoomName.TabIndex = 4;
            lblRoomName.Text = "Living Room";
            lblRoomName.UseMnemonic = false;
            // 
            // lblRoomSubtitle
            // 
            lblRoomSubtitle.AutoSize = true;
            lblRoomSubtitle.BackColor = Color.Transparent;
            lblRoomSubtitle.Font = new Font("Segoe UI", 9F);
            lblRoomSubtitle.ForeColor = Color.FromArgb(165, 161, 194);
            lblRoomSubtitle.Location = new Point(54, 248);
            lblRoomSubtitle.Name = "lblRoomSubtitle";
            lblRoomSubtitle.Size = new Size(101, 20);
            lblRoomSubtitle.TabIndex = 5;
            lblRoomSubtitle.Text = "Relax & Enjoy";
            lblRoomSubtitle.UseMnemonic = false;
            // 
            // lblBulbIcon
            // 
            lblBulbIcon.AutoSize = true;
            lblBulbIcon.BackColor = Color.Transparent;
            lblBulbIcon.Font = new Font("Segoe MDL2 Assets", 11F);
            lblBulbIcon.ForeColor = Color.FromArgb(168, 85, 247);
            lblBulbIcon.Location = new Point(19, 292);
            lblBulbIcon.Name = "lblBulbIcon";
            lblBulbIcon.Size = new Size(28, 19);
            lblBulbIcon.TabIndex = 6;
            lblBulbIcon.Text = "";
            lblBulbIcon.UseMnemonic = false;
            // 
            // lblLightStatus
            // 
            lblLightStatus.AutoSize = true;
            lblLightStatus.BackColor = Color.Transparent;
            lblLightStatus.Font = new Font("Segoe UI", 10.5F, FontStyle.Bold);
            lblLightStatus.ForeColor = Color.FromArgb(168, 85, 247);
            lblLightStatus.Location = new Point(46, 287);
            lblLightStatus.Name = "lblLightStatus";
            lblLightStatus.Size = new Size(93, 25);
            lblLightStatus.TabIndex = 7;
            lblLightStatus.Text = "Lights On";
            lblLightStatus.UseMnemonic = false;
            // 
            // lblSunIcon
            // 
            lblSunIcon.AutoSize = true;
            lblSunIcon.BackColor = Color.Transparent;
            lblSunIcon.Font = new Font("Segoe MDL2 Assets", 10F);
            lblSunIcon.ForeColor = Color.FromArgb(165, 161, 194);
            lblSunIcon.Location = new Point(19, 329);
            lblSunIcon.Name = "lblSunIcon";
            lblSunIcon.Size = new Size(25, 17);
            lblSunIcon.TabIndex = 8;
            lblSunIcon.Text = "";
            lblSunIcon.UseMnemonic = false;
            // 
            // lblBrightness
            // 
            lblBrightness.AutoSize = true;
            lblBrightness.BackColor = Color.Transparent;
            lblBrightness.Font = new Font("Segoe UI", 9.5F);
            lblBrightness.ForeColor = Color.FromArgb(165, 161, 194);
            lblBrightness.Location = new Point(46, 325);
            lblBrightness.Name = "lblBrightness";
            lblBrightness.Size = new Size(83, 21);
            lblBrightness.TabIndex = 9;
            lblBrightness.Text = "Brightness";
            lblBrightness.UseMnemonic = false;
            // 
            // lblBrightnessValue
            // 
            lblBrightnessValue.BackColor = Color.Transparent;
            lblBrightnessValue.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
            lblBrightnessValue.ForeColor = Color.FromArgb(248, 250, 252);
            lblBrightnessValue.Location = new Point(219, 323);
            lblBrightnessValue.Name = "lblBrightnessValue";
            lblBrightnessValue.Size = new Size(66, 29);
            lblBrightnessValue.TabIndex = 10;
            lblBrightnessValue.Text = "75%";
            lblBrightnessValue.TextAlign = ContentAlignment.MiddleRight;
            lblBrightnessValue.UseMnemonic = false;
            // 
            // trackBrightness
            // 
            trackBrightness.AutoSize = false;
            trackBrightness.BackColor = Color.FromArgb(27, 21, 56);
            trackBrightness.Cursor = Cursors.Hand;
            trackBrightness.Location = new Point(11, 360);
            trackBrightness.Margin = new Padding(3, 4, 3, 4);
            trackBrightness.Maximum = 100;
            trackBrightness.Name = "trackBrightness";
            trackBrightness.Size = new Size(281, 40);
            trackBrightness.TabIndex = 11;
            trackBrightness.TickFrequency = 10;
            trackBrightness.TickStyle = TickStyle.None;
            trackBrightness.Value = 75;
            trackBrightness.Scroll += trackBrightness_Scroll;
            // 
            // btnToggle
            // 
            btnToggle.BackColor = Color.FromArgb(124, 58, 237);
            btnToggle.Cursor = Cursors.Hand;
            btnToggle.FlatAppearance.BorderColor = Color.FromArgb(124, 58, 237);
            btnToggle.FlatAppearance.BorderSize = 0;
            btnToggle.FlatAppearance.MouseDownBackColor = Color.FromArgb(109, 40, 217);
            btnToggle.FlatAppearance.MouseOverBackColor = Color.FromArgb(139, 92, 246);
            btnToggle.FlatStyle = FlatStyle.Flat;
            btnToggle.Font = new Font("Segoe UI", 9.75F, FontStyle.Bold);
            btnToggle.ForeColor = Color.FromArgb(248, 250, 252);
            btnToggle.Location = new Point(18, 413);
            btnToggle.Margin = new Padding(3, 4, 3, 4);
            btnToggle.Name = "btnToggle";
            btnToggle.Size = new Size(130, 51);
            btnToggle.TabIndex = 12;
            btnToggle.Text = "Turn Off";
            btnToggle.TextImageRelation = TextImageRelation.ImageBeforeText;
            btnToggle.UseVisualStyleBackColor = false;
            btnToggle.Click += btnToggle_Click;
            // 
            // btnSettings
            // 
            btnSettings.BackColor = Color.FromArgb(21, 17, 46);
            btnSettings.Cursor = Cursors.Hand;
            btnSettings.FlatAppearance.BorderColor = Color.FromArgb(56, 43, 99);
            btnSettings.FlatAppearance.MouseDownBackColor = Color.FromArgb(42, 33, 86);
            btnSettings.FlatAppearance.MouseOverBackColor = Color.FromArgb(34, 27, 69);
            btnSettings.FlatStyle = FlatStyle.Flat;
            btnSettings.Font = new Font("Segoe UI", 9.75F, FontStyle.Bold);
            btnSettings.ForeColor = Color.FromArgb(216, 204, 255);
            btnSettings.Location = new Point(158, 413);
            btnSettings.Margin = new Padding(3, 4, 3, 4);
            btnSettings.Name = "btnSettings";
            btnSettings.Size = new Size(128, 51);
            btnSettings.TabIndex = 13;
            btnSettings.Text = "Settings";
            btnSettings.TextImageRelation = TextImageRelation.ImageBeforeText;
            btnSettings.UseVisualStyleBackColor = false;
            btnSettings.Click += btnSettings_Click;
            // 
            // LightingCardUserControl
            // 
            AutoScaleDimensions = new SizeF(8F, 20F);
            AutoScaleMode = AutoScaleMode.Font;
            BackColor = Color.FromArgb(9, 8, 23);
            Controls.Add(pnlCard);
            Margin = new Padding(3, 4, 3, 4);
            Name = "LightingCardUserControl";
            Size = new Size(405, 488);
            pnlCard.ResumeLayout(false);
            pnlCard.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)picRoom).EndInit();
            ((System.ComponentModel.ISupportInitialize)trackBrightness).EndInit();
            ResumeLayout(false);

        }

        #endregion

        private WinFormsApp2.Controls.RoundedPanel pnlCard;
        private System.Windows.Forms.Label lblOnline;
        private System.Windows.Forms.Label lblFavorite;
        private System.Windows.Forms.PictureBox picRoom;
        private System.Windows.Forms.Label lblRoomIcon;
        private System.Windows.Forms.Label lblRoomName;
        private System.Windows.Forms.Label lblRoomSubtitle;
        private System.Windows.Forms.Label lblBulbIcon;
        private System.Windows.Forms.Label lblLightStatus;
        private System.Windows.Forms.Label lblSunIcon;
        private System.Windows.Forms.Label lblBrightness;
        private System.Windows.Forms.Label lblBrightnessValue;
        private WinFormsApp2.Controls.ModernSlider trackBrightness;
        private System.Windows.Forms.Button btnToggle;
        private System.Windows.Forms.Button btnSettings;
    }
}
```

### `UserControls/ColorControlUserControl.cs`

```csharp
using System;
using System.Drawing;
using System.Windows.Forms;
using WinFormsApp2.classes;
using WinFormsApp2.Controls;

namespace WinFormsApp2.UserControls
{
    // Lets the user choose the light color of all rooms.
    public partial class ColorControlUserControl : UserControl
    {
        internal event Action<LightingChange>? ChangeRequested;
        public ColorControlUserControl()
        {
            InitializeComponent();
        }

        private ColorSwatchButton[] GetSwatches()
        {
            return new ColorSwatchButton[]
            {
                swatchPurple, swatchBlue, swatchCyan, swatchGreen, swatchYellow, swatchOrange, swatchPink
            };
        }

        // One of the 7 round color buttons was clicked
        private void Swatch_Click(object sender, EventArgs e)
        {
            ColorSwatchButton clicked = (ColorSwatchButton)sender;
            MarkSelected(clicked);
            SelectColor(clicked.SwatchColor, clicked.Tag.ToString());
        }

        // The user clicked somewhere on the rainbow bar
        private void gradientBar_ColorPicked(object sender, EventArgs e)
        {
            MarkSelected(null);
            SelectColor(gradientBar.PickedColor, "Custom");
        }

        private void btnCustomColor_Click(object sender, EventArgs e)
        {
            if (colorDialog.ShowDialog() == DialogResult.OK)
            {
                MarkSelected(null);
                SelectColor(colorDialog.Color, "Custom");
            }
        }

        private void MarkSelected(ColorSwatchButton selected)
        {
            foreach (ColorSwatchButton swatch in GetSwatches())
            {
                swatch.Selected = (swatch == selected);
            }
        }

        private void SelectColor(Color color, string colorName)
        {
            ShowColor(color, colorName);
            if (ChangeRequested is { } change)
                change(new(LightingAction.Color, Color: $"#{color.R:X2}{color.G:X2}{color.B:X2}"));
            else
                AppData.SetColorForAllRooms(color);
        }

        internal void ShowColor(Color color, string colorName)
        {
            pnlSelectedColor.FillColor = color;
            pnlSelectedColor.Invalidate();
            lblSelectedColorName.Text = colorName;

        }
    }
}
```

### `UserControls/ColorControlUserControl.Designer.cs`

```csharp
namespace WinFormsApp2.UserControls
{
    partial class ColorControlUserControl
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Component Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            this.components = new System.ComponentModel.Container();
            this.pnlColor = new WinFormsApp2.Controls.RoundedPanel();
            this.lblIcon = new System.Windows.Forms.Label();
            this.lblTitle = new System.Windows.Forms.Label();
            this.lblSubtitle = new System.Windows.Forms.Label();
            this.swatchPurple = new WinFormsApp2.Controls.ColorSwatchButton();
            this.swatchBlue = new WinFormsApp2.Controls.ColorSwatchButton();
            this.swatchCyan = new WinFormsApp2.Controls.ColorSwatchButton();
            this.swatchGreen = new WinFormsApp2.Controls.ColorSwatchButton();
            this.swatchYellow = new WinFormsApp2.Controls.ColorSwatchButton();
            this.swatchOrange = new WinFormsApp2.Controls.ColorSwatchButton();
            this.swatchPink = new WinFormsApp2.Controls.ColorSwatchButton();
            this.gradientBar = new WinFormsApp2.Controls.GradientBar();
            this.lblSelectedText = new System.Windows.Forms.Label();
            this.pnlSelectedColor = new WinFormsApp2.Controls.RoundedPanel();
            this.lblSelectedColorName = new System.Windows.Forms.Label();
            this.btnCustomColor = new System.Windows.Forms.Button();
            this.colorDialog = new System.Windows.Forms.ColorDialog();
            this.pnlColor.SuspendLayout();
            this.SuspendLayout();
            // 
            // pnlColor
            // 
            this.pnlColor.Controls.Add(this.lblIcon);
            this.pnlColor.Controls.Add(this.lblTitle);
            this.pnlColor.Controls.Add(this.lblSubtitle);
            this.pnlColor.Controls.Add(this.swatchPurple);
            this.pnlColor.Controls.Add(this.swatchBlue);
            this.pnlColor.Controls.Add(this.swatchCyan);
            this.pnlColor.Controls.Add(this.swatchGreen);
            this.pnlColor.Controls.Add(this.swatchYellow);
            this.pnlColor.Controls.Add(this.swatchOrange);
            this.pnlColor.Controls.Add(this.swatchPink);
            this.pnlColor.Controls.Add(this.gradientBar);
            this.pnlColor.Controls.Add(this.lblSelectedText);
            this.pnlColor.Controls.Add(this.pnlSelectedColor);
            this.pnlColor.Controls.Add(this.lblSelectedColorName);
            this.pnlColor.Controls.Add(this.btnCustomColor);
            this.pnlColor.BackColor = System.Drawing.Color.Transparent;
            this.pnlColor.BorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(56)))), ((int)(((byte)(43)))), ((int)(((byte)(99)))));
            this.pnlColor.BorderRadius = 16;
            this.pnlColor.BorderThickness = 1F;
            this.pnlColor.FillColor = System.Drawing.Color.FromArgb(((int)(((byte)(27)))), ((int)(((byte)(21)))), ((int)(((byte)(56)))));
            this.pnlColor.Dock = System.Windows.Forms.DockStyle.Fill;
            this.pnlColor.Location = new System.Drawing.Point(0, 0);
            this.pnlColor.Padding = new System.Windows.Forms.Padding(0, 0, 0, 0);
            this.pnlColor.Size = new System.Drawing.Size(346, 210);
            this.pnlColor.Name = "pnlColor";
            this.pnlColor.TabIndex = 0;
            // 
            // lblIcon
            // 
            this.lblIcon.AutoSize = true;
            this.lblIcon.BackColor = System.Drawing.Color.Transparent;
            this.lblIcon.Font = new System.Drawing.Font("Segoe MDL2 Assets", 16F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblIcon.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(192)))), ((int)(((byte)(132)))), ((int)(((byte)(252)))));
            this.lblIcon.Location = new System.Drawing.Point(18, 18);
            this.lblIcon.Size = new System.Drawing.Size(30, 34);
            this.lblIcon.Text = "\uE790";
            this.lblIcon.UseMnemonic = false;
            this.lblIcon.Name = "lblIcon";
            this.lblIcon.TabIndex = 0;
            // 
            // lblTitle
            // 
            this.lblTitle.AutoSize = true;
            this.lblTitle.BackColor = System.Drawing.Color.Transparent;
            this.lblTitle.Font = new System.Drawing.Font("Segoe UI", 12F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.lblTitle.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.lblTitle.Location = new System.Drawing.Point(46, 12);
            this.lblTitle.Size = new System.Drawing.Size(127, 26);
            this.lblTitle.Text = "Color Control";
            this.lblTitle.UseMnemonic = false;
            this.lblTitle.Name = "lblTitle";
            this.lblTitle.TabIndex = 1;
            // 
            // lblSubtitle
            // 
            this.lblSubtitle.AutoSize = true;
            this.lblSubtitle.BackColor = System.Drawing.Color.Transparent;
            this.lblSubtitle.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblSubtitle.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(165)))), ((int)(((byte)(161)))), ((int)(((byte)(194)))));
            this.lblSubtitle.Location = new System.Drawing.Point(47, 37);
            this.lblSubtitle.Size = new System.Drawing.Size(176, 21);
            this.lblSubtitle.Text = "Choose your preferred color";
            this.lblSubtitle.UseMnemonic = false;
            this.lblSubtitle.Name = "lblSubtitle";
            this.lblSubtitle.TabIndex = 2;
            // 
            // swatchPurple
            // 
            this.swatchPurple.BackColor = System.Drawing.Color.Transparent;
            this.swatchPurple.Cursor = System.Windows.Forms.Cursors.Hand;
            this.swatchPurple.Location = new System.Drawing.Point(18, 66);
            this.swatchPurple.Selected = true;
            this.swatchPurple.Size = new System.Drawing.Size(34, 34);
            this.swatchPurple.SwatchColor = System.Drawing.Color.FromArgb(((int)(((byte)(124)))), ((int)(((byte)(58)))), ((int)(((byte)(237)))));
            this.swatchPurple.Tag = "Purple";
            this.swatchPurple.Name = "swatchPurple";
            this.swatchPurple.TabIndex = 3;
            this.swatchPurple.Click += new System.EventHandler(this.Swatch_Click);
            // 
            // swatchBlue
            // 
            this.swatchBlue.BackColor = System.Drawing.Color.Transparent;
            this.swatchBlue.Cursor = System.Windows.Forms.Cursors.Hand;
            this.swatchBlue.Location = new System.Drawing.Point(62, 66);
            this.swatchBlue.Selected = false;
            this.swatchBlue.Size = new System.Drawing.Size(34, 34);
            this.swatchBlue.SwatchColor = System.Drawing.Color.FromArgb(((int)(((byte)(59)))), ((int)(((byte)(130)))), ((int)(((byte)(246)))));
            this.swatchBlue.Tag = "Blue";
            this.swatchBlue.Name = "swatchBlue";
            this.swatchBlue.TabIndex = 4;
            this.swatchBlue.Click += new System.EventHandler(this.Swatch_Click);
            // 
            // swatchCyan
            // 
            this.swatchCyan.BackColor = System.Drawing.Color.Transparent;
            this.swatchCyan.Cursor = System.Windows.Forms.Cursors.Hand;
            this.swatchCyan.Location = new System.Drawing.Point(106, 66);
            this.swatchCyan.Selected = false;
            this.swatchCyan.Size = new System.Drawing.Size(34, 34);
            this.swatchCyan.SwatchColor = System.Drawing.Color.FromArgb(((int)(((byte)(6)))), ((int)(((byte)(182)))), ((int)(((byte)(212)))));
            this.swatchCyan.Tag = "Cyan";
            this.swatchCyan.Name = "swatchCyan";
            this.swatchCyan.TabIndex = 5;
            this.swatchCyan.Click += new System.EventHandler(this.Swatch_Click);
            // 
            // swatchGreen
            // 
            this.swatchGreen.BackColor = System.Drawing.Color.Transparent;
            this.swatchGreen.Cursor = System.Windows.Forms.Cursors.Hand;
            this.swatchGreen.Location = new System.Drawing.Point(150, 66);
            this.swatchGreen.Selected = false;
            this.swatchGreen.Size = new System.Drawing.Size(34, 34);
            this.swatchGreen.SwatchColor = System.Drawing.Color.FromArgb(((int)(((byte)(16)))), ((int)(((byte)(185)))), ((int)(((byte)(129)))));
            this.swatchGreen.Tag = "Green";
            this.swatchGreen.Name = "swatchGreen";
            this.swatchGreen.TabIndex = 6;
            this.swatchGreen.Click += new System.EventHandler(this.Swatch_Click);
            // 
            // swatchYellow
            // 
            this.swatchYellow.BackColor = System.Drawing.Color.Transparent;
            this.swatchYellow.Cursor = System.Windows.Forms.Cursors.Hand;
            this.swatchYellow.Location = new System.Drawing.Point(194, 66);
            this.swatchYellow.Selected = false;
            this.swatchYellow.Size = new System.Drawing.Size(34, 34);
            this.swatchYellow.SwatchColor = System.Drawing.Color.FromArgb(((int)(((byte)(245)))), ((int)(((byte)(158)))), ((int)(((byte)(11)))));
            this.swatchYellow.Tag = "Yellow";
            this.swatchYellow.Name = "swatchYellow";
            this.swatchYellow.TabIndex = 7;
            this.swatchYellow.Click += new System.EventHandler(this.Swatch_Click);
            // 
            // swatchOrange
            // 
            this.swatchOrange.BackColor = System.Drawing.Color.Transparent;
            this.swatchOrange.Cursor = System.Windows.Forms.Cursors.Hand;
            this.swatchOrange.Location = new System.Drawing.Point(238, 66);
            this.swatchOrange.Selected = false;
            this.swatchOrange.Size = new System.Drawing.Size(34, 34);
            this.swatchOrange.SwatchColor = System.Drawing.Color.FromArgb(((int)(((byte)(249)))), ((int)(((byte)(115)))), ((int)(((byte)(22)))));
            this.swatchOrange.Tag = "Orange";
            this.swatchOrange.Name = "swatchOrange";
            this.swatchOrange.TabIndex = 8;
            this.swatchOrange.Click += new System.EventHandler(this.Swatch_Click);
            // 
            // swatchPink
            // 
            this.swatchPink.BackColor = System.Drawing.Color.Transparent;
            this.swatchPink.Cursor = System.Windows.Forms.Cursors.Hand;
            this.swatchPink.Location = new System.Drawing.Point(282, 66);
            this.swatchPink.Selected = false;
            this.swatchPink.Size = new System.Drawing.Size(34, 34);
            this.swatchPink.SwatchColor = System.Drawing.Color.FromArgb(((int)(((byte)(236)))), ((int)(((byte)(72)))), ((int)(((byte)(153)))));
            this.swatchPink.Tag = "Pink";
            this.swatchPink.Name = "swatchPink";
            this.swatchPink.TabIndex = 9;
            this.swatchPink.Click += new System.EventHandler(this.Swatch_Click);
            // 
            // gradientBar
            // 
            this.gradientBar.BackColor = System.Drawing.Color.Transparent;
            this.gradientBar.Location = new System.Drawing.Point(18, 114);
            this.gradientBar.MarkerPosition = 0F;
            this.gradientBar.Size = new System.Drawing.Size(310, 24);
            this.gradientBar.Name = "gradientBar";
            this.gradientBar.TabIndex = 10;
            this.gradientBar.ColorPicked += new System.EventHandler(this.gradientBar_ColorPicked);
            // 
            // lblSelectedText
            // 
            this.lblSelectedText.AutoSize = true;
            this.lblSelectedText.BackColor = System.Drawing.Color.Transparent;
            this.lblSelectedText.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblSelectedText.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(165)))), ((int)(((byte)(161)))), ((int)(((byte)(194)))));
            this.lblSelectedText.Location = new System.Drawing.Point(18, 162);
            this.lblSelectedText.Size = new System.Drawing.Size(62, 21);
            this.lblSelectedText.Text = "Selected:";
            this.lblSelectedText.UseMnemonic = false;
            this.lblSelectedText.Name = "lblSelectedText";
            this.lblSelectedText.TabIndex = 11;
            // 
            // pnlSelectedColor
            // 
            this.pnlSelectedColor.BackColor = System.Drawing.Color.Transparent;
            this.pnlSelectedColor.BorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.pnlSelectedColor.BorderRadius = 11;
            this.pnlSelectedColor.BorderThickness = 1F;
            this.pnlSelectedColor.FillColor = System.Drawing.Color.FromArgb(((int)(((byte)(124)))), ((int)(((byte)(58)))), ((int)(((byte)(237)))));
            this.pnlSelectedColor.Location = new System.Drawing.Point(82, 160);
            this.pnlSelectedColor.Padding = new System.Windows.Forms.Padding(0, 0, 0, 0);
            this.pnlSelectedColor.Size = new System.Drawing.Size(22, 22);
            this.pnlSelectedColor.Name = "pnlSelectedColor";
            this.pnlSelectedColor.TabIndex = 12;
            // 
            // lblSelectedColorName
            // 
            this.lblSelectedColorName.AutoSize = true;
            this.lblSelectedColorName.BackColor = System.Drawing.Color.Transparent;
            this.lblSelectedColorName.Font = new System.Drawing.Font("Segoe UI", 9.5F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.lblSelectedColorName.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.lblSelectedColorName.Location = new System.Drawing.Point(110, 161);
            this.lblSelectedColorName.Size = new System.Drawing.Size(50, 22);
            this.lblSelectedColorName.Text = "Purple";
            this.lblSelectedColorName.UseMnemonic = false;
            this.lblSelectedColorName.Name = "lblSelectedColorName";
            this.lblSelectedColorName.TabIndex = 13;
            // 
            // btnCustomColor
            // 
            this.btnCustomColor.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(21)))), ((int)(((byte)(17)))), ((int)(((byte)(46)))));
            this.btnCustomColor.Cursor = System.Windows.Forms.Cursors.Hand;
            this.btnCustomColor.FlatAppearance.BorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(56)))), ((int)(((byte)(43)))), ((int)(((byte)(99)))));
            this.btnCustomColor.FlatAppearance.BorderSize = 1;
            this.btnCustomColor.FlatAppearance.MouseDownBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(42)))), ((int)(((byte)(33)))), ((int)(((byte)(86)))));
            this.btnCustomColor.FlatAppearance.MouseOverBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(34)))), ((int)(((byte)(27)))), ((int)(((byte)(69)))));
            this.btnCustomColor.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnCustomColor.Font = new System.Drawing.Font("Segoe UI", 9.75F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.btnCustomColor.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(216)))), ((int)(((byte)(204)))), ((int)(((byte)(255)))));
            this.btnCustomColor.ImageAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this.btnCustomColor.Location = new System.Drawing.Point(214, 154);
            this.btnCustomColor.Size = new System.Drawing.Size(114, 36);
            this.btnCustomColor.Text = "Custom";
            this.btnCustomColor.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this.btnCustomColor.TextImageRelation = System.Windows.Forms.TextImageRelation.ImageBeforeText;
            this.btnCustomColor.UseVisualStyleBackColor = false;
            this.btnCustomColor.Name = "btnCustomColor";
            this.btnCustomColor.TabIndex = 14;
            this.btnCustomColor.Click += new System.EventHandler(this.btnCustomColor_Click);
            // 
            // colorDialog
            // 
            this.colorDialog.FullOpen = true;
            // 
            // ColorControlUserControl
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(9)))), ((int)(((byte)(8)))), ((int)(((byte)(23)))));
            this.Controls.Add(this.pnlColor);
            this.Size = new System.Drawing.Size(346, 210);
            this.Name = "ColorControlUserControl";
            this.pnlColor.ResumeLayout(false);
            this.pnlColor.PerformLayout();
            this.ResumeLayout(false);

        }

        #endregion

        private WinFormsApp2.Controls.RoundedPanel pnlColor;
        private System.Windows.Forms.Label lblIcon;
        private System.Windows.Forms.Label lblTitle;
        private System.Windows.Forms.Label lblSubtitle;
        private WinFormsApp2.Controls.ColorSwatchButton swatchPurple;
        private WinFormsApp2.Controls.ColorSwatchButton swatchBlue;
        private WinFormsApp2.Controls.ColorSwatchButton swatchCyan;
        private WinFormsApp2.Controls.ColorSwatchButton swatchGreen;
        private WinFormsApp2.Controls.ColorSwatchButton swatchYellow;
        private WinFormsApp2.Controls.ColorSwatchButton swatchOrange;
        private WinFormsApp2.Controls.ColorSwatchButton swatchPink;
        private WinFormsApp2.Controls.GradientBar gradientBar;
        private System.Windows.Forms.Label lblSelectedText;
        private WinFormsApp2.Controls.RoundedPanel pnlSelectedColor;
        private System.Windows.Forms.Label lblSelectedColorName;
        private System.Windows.Forms.Button btnCustomColor;
        private System.Windows.Forms.ColorDialog colorDialog;
    }
}
```

### `UserControls/QuickActionsUserControl.cs`

```csharp
using System;
using System.Windows.Forms;
using WinFormsApp2.classes;

namespace WinFormsApp2.UserControls
{
    // Four buttons that change all rooms with one click.
    public partial class QuickActionsUserControl : UserControl
    {
        internal event Action<LightingChange>? ChangeRequested;
        public QuickActionsUserControl()
        {
            InitializeComponent();
        }

        private void btnAllOn_Click(object sender, EventArgs e)
        {
            if (ChangeRequested is { } change) change(new(LightingAction.Power, On: true));
            else AppData.AllLightsOn();
        }

        private void btnAllOff_Click(object sender, EventArgs e)
        {
            if (ChangeRequested is { } change) change(new(LightingAction.Power, On: false));
            else AppData.AllLightsOff();
        }

        private void btnNightMode_Click(object sender, EventArgs e)
        {
            if (ChangeRequested is { } change) change(new(LightingAction.Night, Brightness: 20, Color: "#FFA45C"));
            else AppData.NightMode();
        }

        private void btnRelaxMode_Click(object sender, EventArgs e)
        {
            if (ChangeRequested is { } change) change(new(LightingAction.Relax, Brightness: 35, Color: "#A78BFA"));
            else AppData.RelaxMode();
        }
    }
}
```

### `UserControls/QuickActionsUserControl.Designer.cs`

```csharp
namespace WinFormsApp2.UserControls
{
    partial class QuickActionsUserControl
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Component Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            this.pnlQuick = new WinFormsApp2.Controls.RoundedPanel();
            this.lblIcon = new System.Windows.Forms.Label();
            this.lblTitle = new System.Windows.Forms.Label();
            this.lblSubtitle = new System.Windows.Forms.Label();
            this.btnAllOn = new System.Windows.Forms.Button();
            this.btnAllOff = new System.Windows.Forms.Button();
            this.btnNightMode = new System.Windows.Forms.Button();
            this.btnRelaxMode = new System.Windows.Forms.Button();
            this.pnlQuick.SuspendLayout();
            this.SuspendLayout();
            // 
            // pnlQuick
            // 
            this.pnlQuick.Controls.Add(this.lblIcon);
            this.pnlQuick.Controls.Add(this.lblTitle);
            this.pnlQuick.Controls.Add(this.lblSubtitle);
            this.pnlQuick.Controls.Add(this.btnAllOn);
            this.pnlQuick.Controls.Add(this.btnAllOff);
            this.pnlQuick.Controls.Add(this.btnNightMode);
            this.pnlQuick.Controls.Add(this.btnRelaxMode);
            this.pnlQuick.BackColor = System.Drawing.Color.Transparent;
            this.pnlQuick.BorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(56)))), ((int)(((byte)(43)))), ((int)(((byte)(99)))));
            this.pnlQuick.BorderRadius = 16;
            this.pnlQuick.BorderThickness = 1F;
            this.pnlQuick.FillColor = System.Drawing.Color.FromArgb(((int)(((byte)(27)))), ((int)(((byte)(21)))), ((int)(((byte)(56)))));
            this.pnlQuick.Dock = System.Windows.Forms.DockStyle.Fill;
            this.pnlQuick.Location = new System.Drawing.Point(0, 0);
            this.pnlQuick.Padding = new System.Windows.Forms.Padding(0, 0, 0, 0);
            this.pnlQuick.Size = new System.Drawing.Size(408, 210);
            this.pnlQuick.Name = "pnlQuick";
            this.pnlQuick.TabIndex = 0;
            // 
            // lblIcon
            // 
            this.lblIcon.AutoSize = true;
            this.lblIcon.BackColor = System.Drawing.Color.Transparent;
            this.lblIcon.Font = new System.Drawing.Font("Segoe MDL2 Assets", 16F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblIcon.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(192)))), ((int)(((byte)(132)))), ((int)(((byte)(252)))));
            this.lblIcon.Location = new System.Drawing.Point(18, 18);
            this.lblIcon.Size = new System.Drawing.Size(30, 34);
            this.lblIcon.Text = "\uE945";
            this.lblIcon.UseMnemonic = false;
            this.lblIcon.Name = "lblIcon";
            this.lblIcon.TabIndex = 0;
            // 
            // lblTitle
            // 
            this.lblTitle.AutoSize = true;
            this.lblTitle.BackColor = System.Drawing.Color.Transparent;
            this.lblTitle.Font = new System.Drawing.Font("Segoe UI", 12F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.lblTitle.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.lblTitle.Location = new System.Drawing.Point(46, 12);
            this.lblTitle.Size = new System.Drawing.Size(127, 26);
            this.lblTitle.Text = "Quick Actions";
            this.lblTitle.UseMnemonic = false;
            this.lblTitle.Name = "lblTitle";
            this.lblTitle.TabIndex = 1;
            // 
            // lblSubtitle
            // 
            this.lblSubtitle.AutoSize = true;
            this.lblSubtitle.BackColor = System.Drawing.Color.Transparent;
            this.lblSubtitle.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblSubtitle.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(165)))), ((int)(((byte)(161)))), ((int)(((byte)(194)))));
            this.lblSubtitle.Location = new System.Drawing.Point(47, 37);
            this.lblSubtitle.Size = new System.Drawing.Size(144, 21);
            this.lblSubtitle.Text = "Control with one click";
            this.lblSubtitle.UseMnemonic = false;
            this.lblSubtitle.Name = "lblSubtitle";
            this.lblSubtitle.TabIndex = 2;
            // 
            // btnAllOn
            // 
            this.btnAllOn.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(21)))), ((int)(((byte)(17)))), ((int)(((byte)(46)))));
            this.btnAllOn.Cursor = System.Windows.Forms.Cursors.Hand;
            this.btnAllOn.FlatAppearance.BorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(56)))), ((int)(((byte)(43)))), ((int)(((byte)(99)))));
            this.btnAllOn.FlatAppearance.BorderSize = 1;
            this.btnAllOn.FlatAppearance.MouseDownBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(42)))), ((int)(((byte)(33)))), ((int)(((byte)(86)))));
            this.btnAllOn.FlatAppearance.MouseOverBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(34)))), ((int)(((byte)(27)))), ((int)(((byte)(69)))));
            this.btnAllOn.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnAllOn.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.btnAllOn.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.btnAllOn.Image = global::WinFormsApp2.Properties.Resources.qa_all_on;
            this.btnAllOn.ImageAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this.btnAllOn.Location = new System.Drawing.Point(18, 70);
            this.btnAllOn.Padding = new System.Windows.Forms.Padding(0, 12, 0, 8);
            this.btnAllOn.Size = new System.Drawing.Size(86, 118);
            this.btnAllOn.Text = "All\r\nLights ON";
            this.btnAllOn.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this.btnAllOn.TextImageRelation = System.Windows.Forms.TextImageRelation.ImageAboveText;
            this.btnAllOn.UseVisualStyleBackColor = false;
            this.btnAllOn.Name = "btnAllOn";
            this.btnAllOn.TabIndex = 3;
            this.btnAllOn.Click += new System.EventHandler(this.btnAllOn_Click);
            // 
            // btnAllOff
            // 
            this.btnAllOff.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(21)))), ((int)(((byte)(17)))), ((int)(((byte)(46)))));
            this.btnAllOff.Cursor = System.Windows.Forms.Cursors.Hand;
            this.btnAllOff.FlatAppearance.BorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(56)))), ((int)(((byte)(43)))), ((int)(((byte)(99)))));
            this.btnAllOff.FlatAppearance.BorderSize = 1;
            this.btnAllOff.FlatAppearance.MouseDownBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(42)))), ((int)(((byte)(33)))), ((int)(((byte)(86)))));
            this.btnAllOff.FlatAppearance.MouseOverBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(34)))), ((int)(((byte)(27)))), ((int)(((byte)(69)))));
            this.btnAllOff.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnAllOff.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.btnAllOff.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.btnAllOff.Image = null;
            this.btnAllOff.ImageAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this.btnAllOff.Location = new System.Drawing.Point(112, 70);
            this.btnAllOff.Padding = new System.Windows.Forms.Padding(0, 12, 0, 8);
            this.btnAllOff.Size = new System.Drawing.Size(86, 118);
            this.btnAllOff.Text = "All\r\nLights OFF";
            this.btnAllOff.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this.btnAllOff.TextImageRelation = System.Windows.Forms.TextImageRelation.ImageAboveText;
            this.btnAllOff.UseVisualStyleBackColor = false;
            this.btnAllOff.Name = "btnAllOff";
            this.btnAllOff.TabIndex = 4;
            this.btnAllOff.Click += new System.EventHandler(this.btnAllOff_Click);
            // 
            // btnNightMode
            // 
            this.btnNightMode.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(21)))), ((int)(((byte)(17)))), ((int)(((byte)(46)))));
            this.btnNightMode.Cursor = System.Windows.Forms.Cursors.Hand;
            this.btnNightMode.FlatAppearance.BorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(56)))), ((int)(((byte)(43)))), ((int)(((byte)(99)))));
            this.btnNightMode.FlatAppearance.BorderSize = 1;
            this.btnNightMode.FlatAppearance.MouseDownBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(42)))), ((int)(((byte)(33)))), ((int)(((byte)(86)))));
            this.btnNightMode.FlatAppearance.MouseOverBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(34)))), ((int)(((byte)(27)))), ((int)(((byte)(69)))));
            this.btnNightMode.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnNightMode.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.btnNightMode.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.btnNightMode.Image = null;
            this.btnNightMode.ImageAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this.btnNightMode.Location = new System.Drawing.Point(206, 70);
            this.btnNightMode.Padding = new System.Windows.Forms.Padding(0, 12, 0, 8);
            this.btnNightMode.Size = new System.Drawing.Size(86, 118);
            this.btnNightMode.Text = "Night\r\nMode";
            this.btnNightMode.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this.btnNightMode.TextImageRelation = System.Windows.Forms.TextImageRelation.ImageAboveText;
            this.btnNightMode.UseVisualStyleBackColor = false;
            this.btnNightMode.Name = "btnNightMode";
            this.btnNightMode.TabIndex = 5;
            this.btnNightMode.Click += new System.EventHandler(this.btnNightMode_Click);
            // 
            // btnRelaxMode
            // 
            this.btnRelaxMode.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(21)))), ((int)(((byte)(17)))), ((int)(((byte)(46)))));
            this.btnRelaxMode.Cursor = System.Windows.Forms.Cursors.Hand;
            this.btnRelaxMode.FlatAppearance.BorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(56)))), ((int)(((byte)(43)))), ((int)(((byte)(99)))));
            this.btnRelaxMode.FlatAppearance.BorderSize = 1;
            this.btnRelaxMode.FlatAppearance.MouseDownBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(42)))), ((int)(((byte)(33)))), ((int)(((byte)(86)))));
            this.btnRelaxMode.FlatAppearance.MouseOverBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(34)))), ((int)(((byte)(27)))), ((int)(((byte)(69)))));
            this.btnRelaxMode.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnRelaxMode.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.btnRelaxMode.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.btnRelaxMode.Image = null;
            this.btnRelaxMode.ImageAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this.btnRelaxMode.Location = new System.Drawing.Point(300, 70);
            this.btnRelaxMode.Padding = new System.Windows.Forms.Padding(0, 12, 0, 8);
            this.btnRelaxMode.Size = new System.Drawing.Size(86, 118);
            this.btnRelaxMode.Text = "Relax\r\nMode";
            this.btnRelaxMode.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this.btnRelaxMode.TextImageRelation = System.Windows.Forms.TextImageRelation.ImageAboveText;
            this.btnRelaxMode.UseVisualStyleBackColor = false;
            this.btnRelaxMode.Name = "btnRelaxMode";
            this.btnRelaxMode.TabIndex = 6;
            this.btnRelaxMode.Click += new System.EventHandler(this.btnRelaxMode_Click);
            // 
            // QuickActionsUserControl
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(9)))), ((int)(((byte)(8)))), ((int)(((byte)(23)))));
            this.Controls.Add(this.pnlQuick);
            this.Size = new System.Drawing.Size(408, 210);
            this.Name = "QuickActionsUserControl";
            this.pnlQuick.ResumeLayout(false);
            this.pnlQuick.PerformLayout();
            this.ResumeLayout(false);

        }

        #endregion

        private WinFormsApp2.Controls.RoundedPanel pnlQuick;
        private System.Windows.Forms.Label lblIcon;
        private System.Windows.Forms.Label lblTitle;
        private System.Windows.Forms.Label lblSubtitle;
        private System.Windows.Forms.Button btnAllOn;
        private System.Windows.Forms.Button btnAllOff;
        private System.Windows.Forms.Button btnNightMode;
        private System.Windows.Forms.Button btnRelaxMode;
    }
}
```

### `UserControls/SystemOverviewUserControl.cs`

```csharp
using System.Windows.Forms;
using WinFormsApp2.classes;

namespace WinFormsApp2.UserControls
{
    // Small summary card: overall brightness and how many rooms are on / off.
    public partial class SystemOverviewUserControl : UserControl
    {
        public SystemOverviewUserControl()
        {
            InitializeComponent();
        }

        public void RefreshData()
        {
            int average = AppData.GetAverageBrightness();

            gaugeBrightness.Value = average;
            lblOverallValue.Text = average + "%";
            lblOnRoomsValue.Text = AppData.GetOnRoomsCount().ToString();
            lblOffRoomsValue.Text = AppData.GetOffRoomsCount().ToString();
            lblTotalRoomsValue.Text = AppData.Rooms.Count.ToString();
        }

        internal void RefreshDevices(IReadOnlyList<LightingDevice> devices)
        {
            int on = devices.Count(item => item.On && item.Online);
            int offline = devices.Count(item => !item.Online);
            int average = devices.Count == 0 ? 0 : (int)Math.Round(devices.Average(item => item.Brightness));
            gaugeBrightness.Value = average;
            lblOverallValue.Text = $"{average}%";
            lblOnRooms.Text = "Active lights";
            lblOffRooms.Text = "Inactive lights";
            lblTotalRooms.Text = "Rooms with lights";
            lblOnRooms.Width = lblOffRooms.Width = lblTotalRooms.Width = 125;
            lblOnRoomsValue.Text = on.ToString();
            lblOffRoomsValue.Text = (devices.Count - on - offline).ToString();
            lblTotalRoomsValue.Text = devices.Select(item => item.RoomId).Distinct().Count().ToString();
            lblSubtitle.Text = $"{devices.Count} lights · {offline} offline";
        }
    }
}
```

### `UserControls/SystemOverviewUserControl.Designer.cs`

```csharp
namespace WinFormsApp2.UserControls
{
    partial class SystemOverviewUserControl
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Component Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            this.pnlOverview = new WinFormsApp2.Controls.RoundedPanel();
            this.lblIcon = new System.Windows.Forms.Label();
            this.lblTitle = new System.Windows.Forms.Label();
            this.lblSubtitle = new System.Windows.Forms.Label();
            this.gaugeBrightness = new WinFormsApp2.Controls.CircularGauge();
            this.lblOverallTitle = new System.Windows.Forms.Label();
            this.lblOverallValue = new System.Windows.Forms.Label();
            this.lblOnDot = new System.Windows.Forms.Label();
            this.lblOnRooms = new System.Windows.Forms.Label();
            this.lblOnRoomsValue = new System.Windows.Forms.Label();
            this.lblOffDot = new System.Windows.Forms.Label();
            this.lblOffRooms = new System.Windows.Forms.Label();
            this.lblOffRoomsValue = new System.Windows.Forms.Label();
            this.pnlDivider = new System.Windows.Forms.Panel();
            this.lblTotalRooms = new System.Windows.Forms.Label();
            this.lblTotalRoomsValue = new System.Windows.Forms.Label();
            this.pnlOverview.SuspendLayout();
            this.SuspendLayout();
            // 
            // pnlOverview
            // 
            this.pnlOverview.Controls.Add(this.lblIcon);
            this.pnlOverview.Controls.Add(this.lblTitle);
            this.pnlOverview.Controls.Add(this.lblSubtitle);
            this.pnlOverview.Controls.Add(this.gaugeBrightness);
            this.pnlOverview.Controls.Add(this.lblOverallTitle);
            this.pnlOverview.Controls.Add(this.lblOverallValue);
            this.pnlOverview.Controls.Add(this.lblOnDot);
            this.pnlOverview.Controls.Add(this.lblOnRooms);
            this.pnlOverview.Controls.Add(this.lblOnRoomsValue);
            this.pnlOverview.Controls.Add(this.lblOffDot);
            this.pnlOverview.Controls.Add(this.lblOffRooms);
            this.pnlOverview.Controls.Add(this.lblOffRoomsValue);
            this.pnlOverview.Controls.Add(this.pnlDivider);
            this.pnlOverview.Controls.Add(this.lblTotalRooms);
            this.pnlOverview.Controls.Add(this.lblTotalRoomsValue);
            this.pnlOverview.BackColor = System.Drawing.Color.Transparent;
            this.pnlOverview.BorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(56)))), ((int)(((byte)(43)))), ((int)(((byte)(99)))));
            this.pnlOverview.BorderRadius = 16;
            this.pnlOverview.BorderThickness = 1F;
            this.pnlOverview.FillColor = System.Drawing.Color.FromArgb(((int)(((byte)(27)))), ((int)(((byte)(21)))), ((int)(((byte)(56)))));
            this.pnlOverview.Dock = System.Windows.Forms.DockStyle.Fill;
            this.pnlOverview.Location = new System.Drawing.Point(0, 0);
            this.pnlOverview.Padding = new System.Windows.Forms.Padding(0, 0, 0, 0);
            this.pnlOverview.Size = new System.Drawing.Size(332, 210);
            this.pnlOverview.Name = "pnlOverview";
            this.pnlOverview.TabIndex = 0;
            // 
            // lblIcon
            // 
            this.lblIcon.AutoSize = true;
            this.lblIcon.BackColor = System.Drawing.Color.Transparent;
            this.lblIcon.Font = new System.Drawing.Font("Segoe MDL2 Assets", 16F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblIcon.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(192)))), ((int)(((byte)(132)))), ((int)(((byte)(252)))));
            this.lblIcon.Location = new System.Drawing.Point(18, 18);
            this.lblIcon.Size = new System.Drawing.Size(30, 34);
            this.lblIcon.Text = "\uE9D2";
            this.lblIcon.UseMnemonic = false;
            this.lblIcon.Name = "lblIcon";
            this.lblIcon.TabIndex = 0;
            // 
            // lblTitle
            // 
            this.lblTitle.AutoSize = true;
            this.lblTitle.BackColor = System.Drawing.Color.Transparent;
            this.lblTitle.Font = new System.Drawing.Font("Segoe UI", 12F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.lblTitle.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.lblTitle.Location = new System.Drawing.Point(46, 12);
            this.lblTitle.Size = new System.Drawing.Size(146, 26);
            this.lblTitle.Text = "System Overview";
            this.lblTitle.UseMnemonic = false;
            this.lblTitle.Name = "lblTitle";
            this.lblTitle.TabIndex = 1;
            // 
            // lblSubtitle
            // 
            this.lblSubtitle.AutoSize = true;
            this.lblSubtitle.BackColor = System.Drawing.Color.Transparent;
            this.lblSubtitle.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblSubtitle.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(165)))), ((int)(((byte)(161)))), ((int)(((byte)(194)))));
            this.lblSubtitle.Location = new System.Drawing.Point(47, 37);
            this.lblSubtitle.Size = new System.Drawing.Size(163, 21);
            this.lblSubtitle.Text = "Your home lighting status";
            this.lblSubtitle.UseMnemonic = false;
            this.lblSubtitle.Name = "lblSubtitle";
            this.lblSubtitle.TabIndex = 2;
            // 
            // gaugeBrightness
            // 
            this.gaugeBrightness.BackColor = System.Drawing.Color.Transparent;
            this.gaugeBrightness.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.gaugeBrightness.Location = new System.Drawing.Point(18, 72);
            this.gaugeBrightness.ProgressColor = System.Drawing.Color.FromArgb(((int)(((byte)(124)))), ((int)(((byte)(58)))), ((int)(((byte)(237)))));
            this.gaugeBrightness.Size = new System.Drawing.Size(118, 118);
            this.gaugeBrightness.Thickness = 10;
            this.gaugeBrightness.TrackColor = System.Drawing.Color.FromArgb(((int)(((byte)(42)))), ((int)(((byte)(33)))), ((int)(((byte)(86)))));
            this.gaugeBrightness.Value = 54;
            this.gaugeBrightness.Name = "gaugeBrightness";
            this.gaugeBrightness.TabIndex = 3;
            // 
            // lblOverallTitle
            // 
            this.lblOverallTitle.AutoSize = true;
            this.lblOverallTitle.BackColor = System.Drawing.Color.Transparent;
            this.lblOverallTitle.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblOverallTitle.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(165)))), ((int)(((byte)(161)))), ((int)(((byte)(194)))));
            this.lblOverallTitle.Location = new System.Drawing.Point(152, 74);
            this.lblOverallTitle.Size = new System.Drawing.Size(119, 21);
            this.lblOverallTitle.Text = "Overall Brightness";
            this.lblOverallTitle.UseMnemonic = false;
            this.lblOverallTitle.Name = "lblOverallTitle";
            this.lblOverallTitle.TabIndex = 4;
            // 
            // lblOverallValue
            // 
            this.lblOverallValue.AutoSize = false;
            this.lblOverallValue.BackColor = System.Drawing.Color.Transparent;
            this.lblOverallValue.Font = new System.Drawing.Font("Segoe UI", 10F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.lblOverallValue.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.lblOverallValue.Location = new System.Drawing.Point(262, 72);
            this.lblOverallValue.Size = new System.Drawing.Size(52, 22);
            this.lblOverallValue.Text = "54%";
            this.lblOverallValue.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
            this.lblOverallValue.UseMnemonic = false;
            this.lblOverallValue.Name = "lblOverallValue";
            this.lblOverallValue.TabIndex = 5;
            // 
            // lblOnDot
            // 
            this.lblOnDot.AutoSize = true;
            this.lblOnDot.BackColor = System.Drawing.Color.Transparent;
            this.lblOnDot.Font = new System.Drawing.Font("Segoe UI", 8F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblOnDot.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(34)))), ((int)(((byte)(230)))), ((int)(((byte)(168)))));
            this.lblOnDot.Location = new System.Drawing.Point(152, 106);
            this.lblOnDot.Size = new System.Drawing.Size(11, 19);
            this.lblOnDot.Text = "\u25CF";
            this.lblOnDot.UseMnemonic = false;
            this.lblOnDot.Name = "lblOnDot";
            this.lblOnDot.TabIndex = 6;
            // 
            // lblOnRooms
            // 
            this.lblOnRooms.AutoSize = true;
            this.lblOnRooms.BackColor = System.Drawing.Color.Transparent;
            this.lblOnRooms.Font = new System.Drawing.Font("Segoe UI", 9.5F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblOnRooms.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(165)))), ((int)(((byte)(161)))), ((int)(((byte)(194)))));
            this.lblOnRooms.Location = new System.Drawing.Point(170, 106);
            this.lblOnRooms.Size = new System.Drawing.Size(59, 22);
            this.lblOnRooms.Text = "On Rooms";
            this.lblOnRooms.UseMnemonic = false;
            this.lblOnRooms.Name = "lblOnRooms";
            this.lblOnRooms.TabIndex = 7;
            // 
            // lblOnRoomsValue
            // 
            this.lblOnRoomsValue.AutoSize = false;
            this.lblOnRoomsValue.BackColor = System.Drawing.Color.Transparent;
            this.lblOnRoomsValue.Font = new System.Drawing.Font("Segoe UI", 10F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.lblOnRoomsValue.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.lblOnRoomsValue.Location = new System.Drawing.Point(262, 104);
            this.lblOnRoomsValue.Size = new System.Drawing.Size(52, 22);
            this.lblOnRoomsValue.Text = "3";
            this.lblOnRoomsValue.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
            this.lblOnRoomsValue.UseMnemonic = false;
            this.lblOnRoomsValue.Name = "lblOnRoomsValue";
            this.lblOnRoomsValue.TabIndex = 8;
            // 
            // lblOffDot
            // 
            this.lblOffDot.AutoSize = true;
            this.lblOffDot.BackColor = System.Drawing.Color.Transparent;
            this.lblOffDot.Font = new System.Drawing.Font("Segoe UI", 8F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblOffDot.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(107)))), ((int)(((byte)(102)))), ((int)(((byte)(144)))));
            this.lblOffDot.Location = new System.Drawing.Point(152, 134);
            this.lblOffDot.Size = new System.Drawing.Size(11, 19);
            this.lblOffDot.Text = "\u25CF";
            this.lblOffDot.UseMnemonic = false;
            this.lblOffDot.Name = "lblOffDot";
            this.lblOffDot.TabIndex = 9;
            // 
            // lblOffRooms
            // 
            this.lblOffRooms.AutoSize = true;
            this.lblOffRooms.BackColor = System.Drawing.Color.Transparent;
            this.lblOffRooms.Font = new System.Drawing.Font("Segoe UI", 9.5F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblOffRooms.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(165)))), ((int)(((byte)(161)))), ((int)(((byte)(194)))));
            this.lblOffRooms.Location = new System.Drawing.Point(170, 134);
            this.lblOffRooms.Size = new System.Drawing.Size(65, 22);
            this.lblOffRooms.Text = "Off Rooms";
            this.lblOffRooms.UseMnemonic = false;
            this.lblOffRooms.Name = "lblOffRooms";
            this.lblOffRooms.TabIndex = 10;
            // 
            // lblOffRoomsValue
            // 
            this.lblOffRoomsValue.AutoSize = false;
            this.lblOffRoomsValue.BackColor = System.Drawing.Color.Transparent;
            this.lblOffRoomsValue.Font = new System.Drawing.Font("Segoe UI", 10F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.lblOffRoomsValue.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.lblOffRoomsValue.Location = new System.Drawing.Point(262, 132);
            this.lblOffRoomsValue.Size = new System.Drawing.Size(52, 22);
            this.lblOffRoomsValue.Text = "1";
            this.lblOffRoomsValue.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
            this.lblOffRoomsValue.UseMnemonic = false;
            this.lblOffRoomsValue.Name = "lblOffRoomsValue";
            this.lblOffRoomsValue.TabIndex = 11;
            // 
            // pnlDivider
            // 
            this.pnlDivider.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(56)))), ((int)(((byte)(43)))), ((int)(((byte)(99)))));
            this.pnlDivider.Location = new System.Drawing.Point(152, 164);
            this.pnlDivider.Size = new System.Drawing.Size(162, 1);
            this.pnlDivider.Name = "pnlDivider";
            this.pnlDivider.TabIndex = 12;
            // 
            // lblTotalRooms
            // 
            this.lblTotalRooms.AutoSize = true;
            this.lblTotalRooms.BackColor = System.Drawing.Color.Transparent;
            this.lblTotalRooms.Font = new System.Drawing.Font("Segoe UI", 9.5F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblTotalRooms.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(165)))), ((int)(((byte)(161)))), ((int)(((byte)(194)))));
            this.lblTotalRooms.Location = new System.Drawing.Point(152, 174);
            this.lblTotalRooms.Size = new System.Drawing.Size(79, 22);
            this.lblTotalRooms.Text = "Total Rooms";
            this.lblTotalRooms.UseMnemonic = false;
            this.lblTotalRooms.Name = "lblTotalRooms";
            this.lblTotalRooms.TabIndex = 13;
            // 
            // lblTotalRoomsValue
            // 
            this.lblTotalRoomsValue.AutoSize = false;
            this.lblTotalRoomsValue.BackColor = System.Drawing.Color.Transparent;
            this.lblTotalRoomsValue.Font = new System.Drawing.Font("Segoe UI", 10F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.lblTotalRoomsValue.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.lblTotalRoomsValue.Location = new System.Drawing.Point(262, 172);
            this.lblTotalRoomsValue.Size = new System.Drawing.Size(52, 22);
            this.lblTotalRoomsValue.Text = "4";
            this.lblTotalRoomsValue.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
            this.lblTotalRoomsValue.UseMnemonic = false;
            this.lblTotalRoomsValue.Name = "lblTotalRoomsValue";
            this.lblTotalRoomsValue.TabIndex = 14;
            // 
            // SystemOverviewUserControl
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(9)))), ((int)(((byte)(8)))), ((int)(((byte)(23)))));
            this.Controls.Add(this.pnlOverview);
            this.Size = new System.Drawing.Size(332, 210);
            this.Name = "SystemOverviewUserControl";
            this.pnlOverview.ResumeLayout(false);
            this.pnlOverview.PerformLayout();
            this.ResumeLayout(false);

        }

        #endregion

        private WinFormsApp2.Controls.RoundedPanel pnlOverview;
        private System.Windows.Forms.Label lblIcon;
        private System.Windows.Forms.Label lblTitle;
        private System.Windows.Forms.Label lblSubtitle;
        private WinFormsApp2.Controls.CircularGauge gaugeBrightness;
        private System.Windows.Forms.Label lblOverallTitle;
        private System.Windows.Forms.Label lblOverallValue;
        private System.Windows.Forms.Label lblOnDot;
        private System.Windows.Forms.Label lblOnRooms;
        private System.Windows.Forms.Label lblOnRoomsValue;
        private System.Windows.Forms.Label lblOffDot;
        private System.Windows.Forms.Label lblOffRooms;
        private System.Windows.Forms.Label lblOffRoomsValue;
        private System.Windows.Forms.Panel pnlDivider;
        private System.Windows.Forms.Label lblTotalRooms;
        private System.Windows.Forms.Label lblTotalRoomsValue;
    }
}
```

### `Forms/RoomSettingsForm.cs`

```csharp
using System;
using System.Drawing;
using System.Windows.Forms;
using WinFormsApp2.classes;
using WinFormsApp2.Controls;

namespace WinFormsApp2.Forms
{
    // Dialog that lets the user change the settings of one room.
    public partial class RoomSettingsForm : Form
    {
        private RoomData room;
        private Color selectedColor = AppColors.PrimaryPurple;

        public RoomSettingsForm()
        {
            InitializeComponent();
            WinFormsApp2.Controls.RoundedUIHelper.ApplyToForm(this, popup: true);
        }

        // Fill the form with the values of the room
        public void LoadRoom(RoomData roomToEdit)
        {
            room = roomToEdit;

            txtRoomName.Text = room.Name;
            trackBrightness.Value = room.Brightness;
            lblBrightnessValue.Text = room.Brightness + "%";
            chkAutoOff.Checked = room.AutoOffEnabled;
            numAutoOffMinutes.Value = room.AutoOffMinutes;

            selectedColor = room.LightColor;
            ColorSwatchButton[] swatches = GetSwatches();
            foreach (ColorSwatchButton swatch in swatches)
            {
                swatch.Selected = swatch.SwatchColor.ToArgb() == selectedColor.ToArgb();
            }
        }

        internal void LoadDevice(RoomData draft, bool supportsColor)
        {
            LoadRoom(draft);
            txtRoomName.ReadOnly = true;
            lblRoomName.Text = "Device Name";
            chkAutoOff.Enabled = numAutoOffMinutes.Enabled = false;
            foreach (var swatch in GetSwatches())
                swatch.Enabled = supportsColor;
        }

        private ColorSwatchButton[] GetSwatches()
        {
            return new ColorSwatchButton[]
            {
                swatchPurple, swatchBlue, swatchCyan, swatchGreen, swatchYellow, swatchOrange, swatchPink
            };
        }

        private void trackBrightness_Scroll(object sender, EventArgs e)
        {
            lblBrightnessValue.Text = trackBrightness.Value + "%";
        }

        private void Swatch_Click(object sender, EventArgs e)
        {
            ColorSwatchButton clicked = (ColorSwatchButton)sender;
            selectedColor = clicked.SwatchColor;

            foreach (ColorSwatchButton swatch in GetSwatches())
            {
                swatch.Selected = (swatch == clicked);
            }
        }

        private void btnSave_Click(object sender, EventArgs e)
        {
            if (room != null)
            {
                if (txtRoomName.Text.Trim() != "")
                {
                    room.Name = txtRoomName.Text.Trim();
                }
                room.SetBrightness(trackBrightness.Value);
                room.LightColor = selectedColor;
                room.AutoOffEnabled = chkAutoOff.Checked;
                room.AutoOffMinutes = (int)numAutoOffMinutes.Value;
            }

            DialogResult = DialogResult.OK;
            Close();
        }

        private void btnCancel_Click(object sender, EventArgs e)
        {
            DialogResult = DialogResult.Cancel;
            Close();
        }
    }
}
```

### `Forms/RoomSettingsForm.Designer.cs`

```csharp
namespace WinFormsApp2.Forms
{
    partial class RoomSettingsForm
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            this.pnlDialog = new WinFormsApp2.Controls.RoundedPanel();
            this.lblDialogIcon = new System.Windows.Forms.Label();
            this.lblDialogTitle = new System.Windows.Forms.Label();
            this.lblDialogSubtitle = new System.Windows.Forms.Label();
            this.btnCloseDialog = new System.Windows.Forms.Button();
            this.lblRoomName = new System.Windows.Forms.Label();
            this.txtRoomName = new System.Windows.Forms.TextBox();
            this.lblBrightness = new System.Windows.Forms.Label();
            this.lblBrightnessValue = new System.Windows.Forms.Label();
            this.trackBrightness = new System.Windows.Forms.TrackBar();
            this.lblColor = new System.Windows.Forms.Label();
            this.swatchPurple = new WinFormsApp2.Controls.ColorSwatchButton();
            this.swatchBlue = new WinFormsApp2.Controls.ColorSwatchButton();
            this.swatchCyan = new WinFormsApp2.Controls.ColorSwatchButton();
            this.swatchGreen = new WinFormsApp2.Controls.ColorSwatchButton();
            this.swatchYellow = new WinFormsApp2.Controls.ColorSwatchButton();
            this.swatchOrange = new WinFormsApp2.Controls.ColorSwatchButton();
            this.swatchPink = new WinFormsApp2.Controls.ColorSwatchButton();
            this.chkAutoOff = new System.Windows.Forms.CheckBox();
            this.numAutoOffMinutes = new System.Windows.Forms.NumericUpDown();
            this.lblMinutes = new System.Windows.Forms.Label();
            this.btnSave = new System.Windows.Forms.Button();
            this.btnCancel = new System.Windows.Forms.Button();
            this.pnlDialog.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.trackBrightness)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.numAutoOffMinutes)).BeginInit();
            this.SuspendLayout();
            // 
            // pnlDialog
            // 
            this.pnlDialog.Controls.Add(this.lblDialogIcon);
            this.pnlDialog.Controls.Add(this.lblDialogTitle);
            this.pnlDialog.Controls.Add(this.lblDialogSubtitle);
            this.pnlDialog.Controls.Add(this.btnCloseDialog);
            this.pnlDialog.Controls.Add(this.lblRoomName);
            this.pnlDialog.Controls.Add(this.txtRoomName);
            this.pnlDialog.Controls.Add(this.lblBrightness);
            this.pnlDialog.Controls.Add(this.lblBrightnessValue);
            this.pnlDialog.Controls.Add(this.trackBrightness);
            this.pnlDialog.Controls.Add(this.lblColor);
            this.pnlDialog.Controls.Add(this.swatchPurple);
            this.pnlDialog.Controls.Add(this.swatchBlue);
            this.pnlDialog.Controls.Add(this.swatchCyan);
            this.pnlDialog.Controls.Add(this.swatchGreen);
            this.pnlDialog.Controls.Add(this.swatchYellow);
            this.pnlDialog.Controls.Add(this.swatchOrange);
            this.pnlDialog.Controls.Add(this.swatchPink);
            this.pnlDialog.Controls.Add(this.chkAutoOff);
            this.pnlDialog.Controls.Add(this.numAutoOffMinutes);
            this.pnlDialog.Controls.Add(this.lblMinutes);
            this.pnlDialog.Controls.Add(this.btnSave);
            this.pnlDialog.Controls.Add(this.btnCancel);
            this.pnlDialog.BackColor = System.Drawing.Color.Transparent;
            this.pnlDialog.BorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(168)))), ((int)(((byte)(85)))), ((int)(((byte)(247)))));
            this.pnlDialog.BorderRadius = 16;
            this.pnlDialog.BorderThickness = 1F;
            this.pnlDialog.FillColor = System.Drawing.Color.FromArgb(((int)(((byte)(27)))), ((int)(((byte)(21)))), ((int)(((byte)(56)))));
            this.pnlDialog.Dock = System.Windows.Forms.DockStyle.Fill;
            this.pnlDialog.Location = new System.Drawing.Point(0, 0);
            this.pnlDialog.Padding = new System.Windows.Forms.Padding(0, 0, 0, 0);
            this.pnlDialog.Size = new System.Drawing.Size(440, 466);
            this.pnlDialog.Name = "pnlDialog";
            this.pnlDialog.TabIndex = 0;
            // 
            // lblDialogIcon
            // 
            this.lblDialogIcon.AutoSize = true;
            this.lblDialogIcon.BackColor = System.Drawing.Color.Transparent;
            this.lblDialogIcon.Font = new System.Drawing.Font("Segoe MDL2 Assets", 16F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblDialogIcon.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(192)))), ((int)(((byte)(132)))), ((int)(((byte)(252)))));
            this.lblDialogIcon.Location = new System.Drawing.Point(24, 24);
            this.lblDialogIcon.Size = new System.Drawing.Size(30, 34);
            this.lblDialogIcon.Text = "\uE713";
            this.lblDialogIcon.UseMnemonic = false;
            this.lblDialogIcon.Name = "lblDialogIcon";
            this.lblDialogIcon.TabIndex = 0;
            // 
            // lblDialogTitle
            // 
            this.lblDialogTitle.AutoSize = true;
            this.lblDialogTitle.BackColor = System.Drawing.Color.Transparent;
            this.lblDialogTitle.Font = new System.Drawing.Font("Segoe UI", 14F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.lblDialogTitle.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.lblDialogTitle.Location = new System.Drawing.Point(54, 17);
            this.lblDialogTitle.Size = new System.Drawing.Size(147, 30);
            this.lblDialogTitle.Text = "Room Settings";
            this.lblDialogTitle.UseMnemonic = false;
            this.lblDialogTitle.Name = "lblDialogTitle";
            this.lblDialogTitle.TabIndex = 1;
            // 
            // lblDialogSubtitle
            // 
            this.lblDialogSubtitle.AutoSize = true;
            this.lblDialogSubtitle.BackColor = System.Drawing.Color.Transparent;
            this.lblDialogSubtitle.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblDialogSubtitle.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(165)))), ((int)(((byte)(161)))), ((int)(((byte)(194)))));
            this.lblDialogSubtitle.Location = new System.Drawing.Point(56, 48);
            this.lblDialogSubtitle.Size = new System.Drawing.Size(207, 21);
            this.lblDialogSubtitle.Text = "Change the settings of this room";
            this.lblDialogSubtitle.UseMnemonic = false;
            this.lblDialogSubtitle.Name = "lblDialogSubtitle";
            this.lblDialogSubtitle.TabIndex = 2;
            // 
            // btnCloseDialog
            // 
            this.btnCloseDialog.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(27)))), ((int)(((byte)(21)))), ((int)(((byte)(56)))));
            this.btnCloseDialog.Cursor = System.Windows.Forms.Cursors.Hand;
            this.btnCloseDialog.FlatAppearance.BorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(27)))), ((int)(((byte)(21)))), ((int)(((byte)(56)))));
            this.btnCloseDialog.FlatAppearance.BorderSize = 0;
            this.btnCloseDialog.FlatAppearance.MouseDownBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(42)))), ((int)(((byte)(33)))), ((int)(((byte)(86)))));
            this.btnCloseDialog.FlatAppearance.MouseOverBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(244)))), ((int)(((byte)(63)))), ((int)(((byte)(94)))));
            this.btnCloseDialog.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnCloseDialog.Font = new System.Drawing.Font("Segoe MDL2 Assets", 9F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.btnCloseDialog.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(165)))), ((int)(((byte)(161)))), ((int)(((byte)(194)))));
            this.btnCloseDialog.Location = new System.Drawing.Point(390, 16);
            this.btnCloseDialog.Size = new System.Drawing.Size(34, 34);
            this.btnCloseDialog.Text = "\uE8BB";
            this.btnCloseDialog.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this.btnCloseDialog.UseVisualStyleBackColor = false;
            this.btnCloseDialog.Name = "btnCloseDialog";
            this.btnCloseDialog.TabIndex = 3;
            this.btnCloseDialog.Click += new System.EventHandler(this.btnCancel_Click);
            // 
            // lblRoomName
            // 
            this.lblRoomName.AutoSize = true;
            this.lblRoomName.BackColor = System.Drawing.Color.Transparent;
            this.lblRoomName.Font = new System.Drawing.Font("Segoe UI", 9.5F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblRoomName.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(165)))), ((int)(((byte)(161)))), ((int)(((byte)(194)))));
            this.lblRoomName.Location = new System.Drawing.Point(24, 90);
            this.lblRoomName.Size = new System.Drawing.Size(65, 22);
            this.lblRoomName.Text = "Room Name";
            this.lblRoomName.UseMnemonic = false;
            this.lblRoomName.Name = "lblRoomName";
            this.lblRoomName.TabIndex = 4;
            // 
            // txtRoomName
            // 
            this.txtRoomName.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(21)))), ((int)(((byte)(17)))), ((int)(((byte)(46)))));
            this.txtRoomName.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this.txtRoomName.Font = new System.Drawing.Font("Segoe UI", 11F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.txtRoomName.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.txtRoomName.Location = new System.Drawing.Point(24, 114);
            this.txtRoomName.Size = new System.Drawing.Size(392, 27);
            this.txtRoomName.Text = "Living Room";
            this.txtRoomName.Name = "txtRoomName";
            this.txtRoomName.TabIndex = 5;
            // 
            // lblBrightness
            // 
            this.lblBrightness.AutoSize = true;
            this.lblBrightness.BackColor = System.Drawing.Color.Transparent;
            this.lblBrightness.Font = new System.Drawing.Font("Segoe UI", 9.5F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblBrightness.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(165)))), ((int)(((byte)(161)))), ((int)(((byte)(194)))));
            this.lblBrightness.Location = new System.Drawing.Point(24, 158);
            this.lblBrightness.Size = new System.Drawing.Size(72, 22);
            this.lblBrightness.Text = "Brightness";
            this.lblBrightness.UseMnemonic = false;
            this.lblBrightness.Name = "lblBrightness";
            this.lblBrightness.TabIndex = 6;
            // 
            // lblBrightnessValue
            // 
            this.lblBrightnessValue.AutoSize = false;
            this.lblBrightnessValue.BackColor = System.Drawing.Color.Transparent;
            this.lblBrightnessValue.Font = new System.Drawing.Font("Segoe UI", 10.5F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.lblBrightnessValue.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.lblBrightnessValue.Location = new System.Drawing.Point(346, 156);
            this.lblBrightnessValue.Size = new System.Drawing.Size(70, 24);
            this.lblBrightnessValue.Text = "75%";
            this.lblBrightnessValue.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
            this.lblBrightnessValue.UseMnemonic = false;
            this.lblBrightnessValue.Name = "lblBrightnessValue";
            this.lblBrightnessValue.TabIndex = 7;
            // 
            // trackBrightness
            // 
            this.trackBrightness.AutoSize = false;
            this.trackBrightness.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(27)))), ((int)(((byte)(21)))), ((int)(((byte)(56)))));
            this.trackBrightness.Cursor = System.Windows.Forms.Cursors.Hand;
            this.trackBrightness.Location = new System.Drawing.Point(18, 184);
            this.trackBrightness.Maximum = 100;
            this.trackBrightness.Size = new System.Drawing.Size(404, 30);
            this.trackBrightness.TickFrequency = 10;
            this.trackBrightness.TickStyle = System.Windows.Forms.TickStyle.None;
            this.trackBrightness.Value = 75;
            this.trackBrightness.Name = "trackBrightness";
            this.trackBrightness.TabIndex = 8;
            this.trackBrightness.Scroll += new System.EventHandler(this.trackBrightness_Scroll);
            // 
            // lblColor
            // 
            this.lblColor.AutoSize = true;
            this.lblColor.BackColor = System.Drawing.Color.Transparent;
            this.lblColor.Font = new System.Drawing.Font("Segoe UI", 9.5F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblColor.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(165)))), ((int)(((byte)(161)))), ((int)(((byte)(194)))));
            this.lblColor.Location = new System.Drawing.Point(24, 230);
            this.lblColor.Size = new System.Drawing.Size(79, 22);
            this.lblColor.Text = "Light Color";
            this.lblColor.UseMnemonic = false;
            this.lblColor.Name = "lblColor";
            this.lblColor.TabIndex = 9;
            // 
            // swatchPurple
            // 
            this.swatchPurple.BackColor = System.Drawing.Color.Transparent;
            this.swatchPurple.Cursor = System.Windows.Forms.Cursors.Hand;
            this.swatchPurple.Location = new System.Drawing.Point(24, 258);
            this.swatchPurple.Selected = true;
            this.swatchPurple.Size = new System.Drawing.Size(34, 34);
            this.swatchPurple.SwatchColor = System.Drawing.Color.FromArgb(((int)(((byte)(124)))), ((int)(((byte)(58)))), ((int)(((byte)(237)))));
            this.swatchPurple.Tag = "Purple";
            this.swatchPurple.Name = "swatchPurple";
            this.swatchPurple.TabIndex = 10;
            this.swatchPurple.Click += new System.EventHandler(this.Swatch_Click);
            // 
            // swatchBlue
            // 
            this.swatchBlue.BackColor = System.Drawing.Color.Transparent;
            this.swatchBlue.Cursor = System.Windows.Forms.Cursors.Hand;
            this.swatchBlue.Location = new System.Drawing.Point(70, 258);
            this.swatchBlue.Selected = false;
            this.swatchBlue.Size = new System.Drawing.Size(34, 34);
            this.swatchBlue.SwatchColor = System.Drawing.Color.FromArgb(((int)(((byte)(59)))), ((int)(((byte)(130)))), ((int)(((byte)(246)))));
            this.swatchBlue.Tag = "Blue";
            this.swatchBlue.Name = "swatchBlue";
            this.swatchBlue.TabIndex = 11;
            this.swatchBlue.Click += new System.EventHandler(this.Swatch_Click);
            // 
            // swatchCyan
            // 
            this.swatchCyan.BackColor = System.Drawing.Color.Transparent;
            this.swatchCyan.Cursor = System.Windows.Forms.Cursors.Hand;
            this.swatchCyan.Location = new System.Drawing.Point(116, 258);
            this.swatchCyan.Selected = false;
            this.swatchCyan.Size = new System.Drawing.Size(34, 34);
            this.swatchCyan.SwatchColor = System.Drawing.Color.FromArgb(((int)(((byte)(6)))), ((int)(((byte)(182)))), ((int)(((byte)(212)))));
            this.swatchCyan.Tag = "Cyan";
            this.swatchCyan.Name = "swatchCyan";
            this.swatchCyan.TabIndex = 12;
            this.swatchCyan.Click += new System.EventHandler(this.Swatch_Click);
            // 
            // swatchGreen
            // 
            this.swatchGreen.BackColor = System.Drawing.Color.Transparent;
            this.swatchGreen.Cursor = System.Windows.Forms.Cursors.Hand;
            this.swatchGreen.Location = new System.Drawing.Point(162, 258);
            this.swatchGreen.Selected = false;
            this.swatchGreen.Size = new System.Drawing.Size(34, 34);
            this.swatchGreen.SwatchColor = System.Drawing.Color.FromArgb(((int)(((byte)(16)))), ((int)(((byte)(185)))), ((int)(((byte)(129)))));
            this.swatchGreen.Tag = "Green";
            this.swatchGreen.Name = "swatchGreen";
            this.swatchGreen.TabIndex = 13;
            this.swatchGreen.Click += new System.EventHandler(this.Swatch_Click);
            // 
            // swatchYellow
            // 
            this.swatchYellow.BackColor = System.Drawing.Color.Transparent;
            this.swatchYellow.Cursor = System.Windows.Forms.Cursors.Hand;
            this.swatchYellow.Location = new System.Drawing.Point(208, 258);
            this.swatchYellow.Selected = false;
            this.swatchYellow.Size = new System.Drawing.Size(34, 34);
            this.swatchYellow.SwatchColor = System.Drawing.Color.FromArgb(((int)(((byte)(245)))), ((int)(((byte)(158)))), ((int)(((byte)(11)))));
            this.swatchYellow.Tag = "Yellow";
            this.swatchYellow.Name = "swatchYellow";
            this.swatchYellow.TabIndex = 14;
            this.swatchYellow.Click += new System.EventHandler(this.Swatch_Click);
            // 
            // swatchOrange
            // 
            this.swatchOrange.BackColor = System.Drawing.Color.Transparent;
            this.swatchOrange.Cursor = System.Windows.Forms.Cursors.Hand;
            this.swatchOrange.Location = new System.Drawing.Point(254, 258);
            this.swatchOrange.Selected = false;
            this.swatchOrange.Size = new System.Drawing.Size(34, 34);
            this.swatchOrange.SwatchColor = System.Drawing.Color.FromArgb(((int)(((byte)(249)))), ((int)(((byte)(115)))), ((int)(((byte)(22)))));
            this.swatchOrange.Tag = "Orange";
            this.swatchOrange.Name = "swatchOrange";
            this.swatchOrange.TabIndex = 15;
            this.swatchOrange.Click += new System.EventHandler(this.Swatch_Click);
            // 
            // swatchPink
            // 
            this.swatchPink.BackColor = System.Drawing.Color.Transparent;
            this.swatchPink.Cursor = System.Windows.Forms.Cursors.Hand;
            this.swatchPink.Location = new System.Drawing.Point(300, 258);
            this.swatchPink.Selected = false;
            this.swatchPink.Size = new System.Drawing.Size(34, 34);
            this.swatchPink.SwatchColor = System.Drawing.Color.FromArgb(((int)(((byte)(236)))), ((int)(((byte)(72)))), ((int)(((byte)(153)))));
            this.swatchPink.Tag = "Pink";
            this.swatchPink.Name = "swatchPink";
            this.swatchPink.TabIndex = 16;
            this.swatchPink.Click += new System.EventHandler(this.Swatch_Click);
            // 
            // chkAutoOff
            // 
            this.chkAutoOff.AutoSize = true;
            this.chkAutoOff.BackColor = System.Drawing.Color.Transparent;
            this.chkAutoOff.Checked = false;
            this.chkAutoOff.Cursor = System.Windows.Forms.Cursors.Hand;
            this.chkAutoOff.Font = new System.Drawing.Font("Segoe UI", 10F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.chkAutoOff.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.chkAutoOff.Location = new System.Drawing.Point(24, 315);
            this.chkAutoOff.Size = new System.Drawing.Size(226, 23);
            this.chkAutoOff.Text = "Turn off automatically after";
            this.chkAutoOff.UseVisualStyleBackColor = true;
            this.chkAutoOff.Name = "chkAutoOff";
            this.chkAutoOff.TabIndex = 17;
            // 
            // numAutoOffMinutes
            // 
            this.numAutoOffMinutes.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(21)))), ((int)(((byte)(17)))), ((int)(((byte)(46)))));
            this.numAutoOffMinutes.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this.numAutoOffMinutes.Font = new System.Drawing.Font("Segoe UI", 10F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.numAutoOffMinutes.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.numAutoOffMinutes.Location = new System.Drawing.Point(262, 314);
            this.numAutoOffMinutes.Maximum = new decimal(new int[] {

            240,

            0,

            0,

            0});
            this.numAutoOffMinutes.Minimum = new decimal(new int[] {

            1,

            0,

            0,

            0});
            this.numAutoOffMinutes.Size = new System.Drawing.Size(70, 25);
            this.numAutoOffMinutes.Value = new decimal(new int[] {

            30,

            0,

            0,

            0});
            this.numAutoOffMinutes.Name = "numAutoOffMinutes";
            this.numAutoOffMinutes.TabIndex = 18;
            // 
            // lblMinutes
            // 
            this.lblMinutes.AutoSize = true;
            this.lblMinutes.BackColor = System.Drawing.Color.Transparent;
            this.lblMinutes.Font = new System.Drawing.Font("Segoe UI", 9.5F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblMinutes.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(165)))), ((int)(((byte)(161)))), ((int)(((byte)(194)))));
            this.lblMinutes.Location = new System.Drawing.Point(338, 317);
            this.lblMinutes.Size = new System.Drawing.Size(52, 22);
            this.lblMinutes.Text = "minutes";
            this.lblMinutes.UseMnemonic = false;
            this.lblMinutes.Name = "lblMinutes";
            this.lblMinutes.TabIndex = 19;
            // 
            // btnSave
            // 
            this.btnSave.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(124)))), ((int)(((byte)(58)))), ((int)(((byte)(237)))));
            this.btnSave.Cursor = System.Windows.Forms.Cursors.Hand;
            this.btnSave.FlatAppearance.BorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(124)))), ((int)(((byte)(58)))), ((int)(((byte)(237)))));
            this.btnSave.FlatAppearance.BorderSize = 0;
            this.btnSave.FlatAppearance.MouseDownBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(109)))), ((int)(((byte)(40)))), ((int)(((byte)(217)))));
            this.btnSave.FlatAppearance.MouseOverBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(139)))), ((int)(((byte)(92)))), ((int)(((byte)(246)))));
            this.btnSave.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnSave.Font = new System.Drawing.Font("Segoe UI", 9.75F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.btnSave.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.btnSave.Image = null;
            this.btnSave.ImageAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this.btnSave.Location = new System.Drawing.Point(24, 398);
            this.btnSave.Size = new System.Drawing.Size(190, 44);
            this.btnSave.Text = "Save";
            this.btnSave.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this.btnSave.TextImageRelation = System.Windows.Forms.TextImageRelation.ImageBeforeText;
            this.btnSave.UseVisualStyleBackColor = false;
            this.btnSave.Name = "btnSave";
            this.btnSave.TabIndex = 20;
            this.btnSave.Click += new System.EventHandler(this.btnSave_Click);
            // 
            // btnCancel
            // 
            this.btnCancel.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(21)))), ((int)(((byte)(17)))), ((int)(((byte)(46)))));
            this.btnCancel.Cursor = System.Windows.Forms.Cursors.Hand;
            this.btnCancel.FlatAppearance.BorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(56)))), ((int)(((byte)(43)))), ((int)(((byte)(99)))));
            this.btnCancel.FlatAppearance.BorderSize = 1;
            this.btnCancel.FlatAppearance.MouseDownBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(42)))), ((int)(((byte)(33)))), ((int)(((byte)(86)))));
            this.btnCancel.FlatAppearance.MouseOverBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(34)))), ((int)(((byte)(27)))), ((int)(((byte)(69)))));
            this.btnCancel.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnCancel.Font = new System.Drawing.Font("Segoe UI", 9.75F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.btnCancel.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(216)))), ((int)(((byte)(204)))), ((int)(((byte)(255)))));
            this.btnCancel.Location = new System.Drawing.Point(226, 398);
            this.btnCancel.Size = new System.Drawing.Size(190, 44);
            this.btnCancel.Text = "Cancel";
            this.btnCancel.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this.btnCancel.UseVisualStyleBackColor = false;
            this.btnCancel.DialogResult = System.Windows.Forms.DialogResult.Cancel;
            this.btnCancel.Name = "btnCancel";
            this.btnCancel.TabIndex = 21;
            this.btnCancel.Click += new System.EventHandler(this.btnCancel_Click);
            // 
            // RoomSettingsForm
            // 
            this.AcceptButton = this.btnSave;
            this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(9)))), ((int)(((byte)(8)))), ((int)(((byte)(23)))));
            this.CancelButton = this.btnCancel;
            this.ClientSize = new System.Drawing.Size(440, 466);
            this.Controls.Add(this.pnlDialog);
            this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.None;
            this.ShowInTaskbar = false;
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            this.Text = "Room Settings";
            this.Name = "RoomSettingsForm";
            ((System.ComponentModel.ISupportInitialize)(this.trackBrightness)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.numAutoOffMinutes)).EndInit();
            this.pnlDialog.ResumeLayout(false);
            this.pnlDialog.PerformLayout();
            this.ResumeLayout(false);
            this.PerformLayout();

        }

        #endregion

        private WinFormsApp2.Controls.RoundedPanel pnlDialog;
        private System.Windows.Forms.Label lblDialogIcon;
        private System.Windows.Forms.Label lblDialogTitle;
        private System.Windows.Forms.Label lblDialogSubtitle;
        private System.Windows.Forms.Button btnCloseDialog;
        private System.Windows.Forms.Label lblRoomName;
        private System.Windows.Forms.TextBox txtRoomName;
        private System.Windows.Forms.Label lblBrightness;
        private System.Windows.Forms.Label lblBrightnessValue;
        private System.Windows.Forms.TrackBar trackBrightness;
        private System.Windows.Forms.Label lblColor;
        private WinFormsApp2.Controls.ColorSwatchButton swatchPurple;
        private WinFormsApp2.Controls.ColorSwatchButton swatchBlue;
        private WinFormsApp2.Controls.ColorSwatchButton swatchCyan;
        private WinFormsApp2.Controls.ColorSwatchButton swatchGreen;
        private WinFormsApp2.Controls.ColorSwatchButton swatchYellow;
        private WinFormsApp2.Controls.ColorSwatchButton swatchOrange;
        private WinFormsApp2.Controls.ColorSwatchButton swatchPink;
        private System.Windows.Forms.CheckBox chkAutoOff;
        private System.Windows.Forms.NumericUpDown numAutoOffMinutes;
        private System.Windows.Forms.Label lblMinutes;
        private System.Windows.Forms.Button btnSave;
        private System.Windows.Forms.Button btnCancel;
    }
}
```

### `UserControls/Form1.cs`

```csharp
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace WinFormsApp2.UserControls
{
    public partial class Form1 : Form
    {
        public Form1()
        {
            InitializeComponent();
            WinFormsApp2.Controls.RoundedUIHelper.ApplyToForm(this, popup: true);
        }
    }
}
```

### `UserControls/Form1.Designer.cs`

```csharp
namespace WinFormsApp2.UserControls
{
    partial class Form1
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            this.components = new System.ComponentModel.Container();
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(800, 450);
            this.Text = "Form1";
        }

        #endregion
    }
}
```

### `Popups/Form1.cs`

```csharp
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace WinFormsApp2.Popups
{
    public partial class lightiningsystem : Form
    {
        public lightiningsystem()
        {
            InitializeComponent();
            WinFormsApp2.Controls.RoundedUIHelper.ApplyToForm(this, popup: true);
        }

        private void btnsave_Click(object sender, EventArgs e)
        {

        }
    }
}
```

### `Popups/Form1.Designer.cs`

```csharp
namespace WinFormsApp2.Popups
{
    partial class lightiningsystem
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            pnllighting = new Panel();
            btncancel = new Button();
            btnsave = new Button();
            trackbarlightinig = new TrackBar();
            label1 = new Label();
            lblbrightness = new Label();
            btnturnoff = new Button();
            lbllightson = new Label();
            lbllivingroom = new Label();
            lbllighting = new Label();
            pnllighting.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)trackbarlightinig).BeginInit();
            SuspendLayout();
            // 
            // pnllighting
            // 
            pnllighting.AutoScroll = true;
            pnllighting.BackColor = Color.FromArgb(27, 21, 56);
            pnllighting.Controls.Add(btncancel);
            pnllighting.Controls.Add(btnsave);
            pnllighting.Controls.Add(trackbarlightinig);
            pnllighting.Controls.Add(label1);
            pnllighting.Controls.Add(lblbrightness);
            pnllighting.Controls.Add(btnturnoff);
            pnllighting.Controls.Add(lbllightson);
            pnllighting.Controls.Add(lbllivingroom);
            pnllighting.Controls.Add(lbllighting);
            pnllighting.Location = new Point(20, 20);
            pnllighting.Name = "pnllighting";
            pnllighting.Size = new Size(323, 341);
            pnllighting.TabIndex = 0;
            // 
            // btncancel
            // 
            btncancel.DialogResult = DialogResult.OK;
            btncancel.FlatStyle = FlatStyle.Flat;
            btncancel.Font = new Font("Segoe UI", 12F, FontStyle.Bold, GraphicsUnit.Point, 0);
            btncancel.ForeColor = Color.White;
            btncancel.Location = new Point(180, 278);
            btncancel.Name = "btncancel";
            btncancel.Size = new Size(94, 44);
            btncancel.TabIndex = 8;
            btncancel.Text = "cancel";
            btncancel.UseVisualStyleBackColor = true;
            // 
            // btnsave
            // 
            btnsave.DialogResult = DialogResult.OK;
            btnsave.FlatStyle = FlatStyle.Flat;
            btnsave.Font = new Font("Segoe UI", 12F, FontStyle.Bold, GraphicsUnit.Point, 0);
            btnsave.ForeColor = Color.White;
            btnsave.Location = new Point(22, 278);
            btnsave.Name = "btnsave";
            btnsave.Size = new Size(124, 44);
            btnsave.TabIndex = 7;
            btnsave.Text = "save";
            btnsave.UseVisualStyleBackColor = true;
            btnsave.Click += btnsave_Click;
            // 
            // trackbarlightinig
            // 
            trackbarlightinig.Location = new Point(144, 153);
            trackbarlightinig.Maximum = 100;
            trackbarlightinig.Name = "trackbarlightinig";
            trackbarlightinig.Size = new Size(130, 56);
            trackbarlightinig.TabIndex = 6;
            trackbarlightinig.TickStyle = TickStyle.None;
            // 
            // label1
            // 
            label1.AutoSize = true;
            label1.Font = new Font("Segoe UI", 10.2F, FontStyle.Bold, GraphicsUnit.Point, 0);
            label1.ForeColor = Color.White;
            label1.Location = new Point(168, 223);
            label1.Name = "label1";
            label1.Size = new Size(100, 23);
            label1.TabIndex = 5;
            label1.Text = "percentage";
            // 
            // lblbrightness
            // 
            lblbrightness.AutoSize = true;
            lblbrightness.Font = new Font("Segoe UI", 10.8F, FontStyle.Bold, GraphicsUnit.Point, 0);
            lblbrightness.ForeColor = Color.FromArgb(170, 165, 200);
            lblbrightness.Location = new Point(23, 234);
            lblbrightness.Name = "lblbrightness";
            lblbrightness.Size = new Size(102, 25);
            lblbrightness.TabIndex = 4;
            lblbrightness.Text = "Brightness";
            // 
            // btnturnoff
            // 
            btnturnoff.BackColor = Color.FromArgb(124, 58, 237);
            btnturnoff.FlatAppearance.BorderSize = 0;
            btnturnoff.FlatStyle = FlatStyle.Flat;
            btnturnoff.ForeColor = Color.White;
            btnturnoff.Location = new Point(23, 192);
            btnturnoff.Name = "btnturnoff";
            btnturnoff.Size = new Size(94, 29);
            btnturnoff.TabIndex = 3;
            btnturnoff.Text = "Turn Off";
            btnturnoff.UseVisualStyleBackColor = false;
            // 
            // lbllightson
            // 
            lbllightson.AutoSize = true;
            lbllightson.Font = new Font("Segoe UI", 12F, FontStyle.Bold, GraphicsUnit.Point, 0);
            lbllightson.ForeColor = Color.FromArgb(167, 139, 250);
            lbllightson.Location = new Point(22, 142);
            lbllightson.Name = "lbllightson";
            lbllightson.Size = new Size(95, 28);
            lbllightson.TabIndex = 2;
            lbllightson.Text = "lights on";
            // 
            // lbllivingroom
            // 
            lbllivingroom.AutoSize = true;
            lbllivingroom.Font = new Font("Segoe UI", 16.2F, FontStyle.Bold, GraphicsUnit.Point, 0);
            lbllivingroom.ForeColor = Color.FromArgb(170, 165, 200);
            lbllivingroom.Location = new Point(22, 85);
            lbllivingroom.Name = "lbllivingroom";
            lbllivingroom.Size = new Size(169, 38);
            lbllivingroom.TabIndex = 1;
            lbllivingroom.Text = "living room";
            // 
            // lbllighting
            // 
            lbllighting.AutoSize = true;
            lbllighting.Font = new Font("Segoe UI", 16.2F, FontStyle.Bold, GraphicsUnit.Point, 0);
            lbllighting.ForeColor = Color.White;
            lbllighting.Location = new Point(22, 30);
            lbllighting.Name = "lbllighting";
            lbllighting.Size = new Size(177, 38);
            lbllighting.TabIndex = 0;
            lbllighting.Text = "light setting";
            // 
            // lightiningsystem
            // 
            AutoScaleDimensions = new SizeF(8F, 20F);
            AutoScaleMode = AutoScaleMode.Font;
            BackColor = Color.FromArgb(9, 8, 23);
            ClientSize = new Size(382, 373);
            Controls.Add(pnllighting);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Name = "lightiningsystem";
            StartPosition = FormStartPosition.CenterParent;
            Text = "Form1";
            pnllighting.ResumeLayout(false);
            pnllighting.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)trackbarlightinig).EndInit();
            ResumeLayout(false);
        }

        #endregion

        private Panel pnllighting;
        private Label lbllighting;
        private Button btnturnoff;
        private Label lbllightson;
        private Label lbllivingroom;
        private Label label1;
        private Label lblbrightness;
        private Button btncancel;
        private Button btnsave;
        private TrackBar trackbarlightinig;
    }
}
```

### `UserControls/OverviewUserControl.cs`

```csharp
using System;
using System.Windows.Forms;
using WinFormsApp2.classes;
using WinFormsApp2.Controls;

namespace WinFormsApp2.UserControls
{
    // The Overview page: statistic cards and the brightness of every room.
    public partial class OverviewUserControl : UserControl
    {
        public OverviewUserControl()
        {
            InitializeComponent();
        }

        public void RefreshData()
        {
            int roomCount = AppData.Rooms.Count;
            int onCount = AppData.GetOnRoomsCount();
            int offCount = AppData.GetOffRoomsCount();
            int average = AppData.GetAverageBrightness();
            double watts = AppData.GetTotalWatts();
            double maxWatts = roomCount * 60.0;

            // Statistic cards
            lblTotalRoomsValue.Text = roomCount.ToString();
            lblLightsOnValue.Text = onCount.ToString();
            lblLightsOffValue.Text = offCount.ToString();
            lblAvgBrightnessValue.Text = average + "%";
            lblEnergyValue.Text = Math.Round(watts) + " W";

            progressTotalRooms.Value = 100;
            progressLightsOn.Value = onCount * 100 / roomCount;
            progressLightsOff.Value = offCount * 100 / roomCount;
            progressAvgBrightness.Value = average;
            progressEnergy.Value = (int)(watts * 100 / maxWatts);

            // Room brightness list
            Label[] nameLabels = { lblLivingRoomName, lblBedroomName, lblKitchenName, lblBathroomName };
            Label[] statusLabels = { lblLivingRoomStatus, lblBedroomStatus, lblKitchenStatus, lblBathroomStatus };
            Label[] valueLabels = { lblLivingRoomValue, lblBedroomValue, lblKitchenValue, lblBathroomValue };
            SimpleProgressBar[] bars = { progressLivingRoom, progressBedroom, progressKitchen, progressBathroom };

            for (int i = 0; i < roomCount; i++)
            {
                RoomData room = AppData.Rooms[i];
                nameLabels[i].Text = room.Name;
                statusLabels[i].Text = room.IsOn ? "On" : "Off";
                statusLabels[i].ForeColor = room.IsOn ? AppColors.OnlineGreen : AppColors.SecondaryText;
                valueLabels[i].Text = room.Brightness + "%";
                bars[i].Value = room.Brightness;
                bars[i].BarColor = room.LightColor;
            }
        }
    }
}
```

### `UserControls/OverviewUserControl.Designer.cs`

```csharp
namespace WinFormsApp2.UserControls
{
    partial class OverviewUserControl
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Component Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            this.pnlTitleIcon = new WinFormsApp2.Controls.RoundedPanel();
            this.lblTitleIcon = new System.Windows.Forms.Label();
            this.lblTitle = new System.Windows.Forms.Label();
            this.lblSubtitle = new System.Windows.Forms.Label();
            this.pnlTotalRooms = new WinFormsApp2.Controls.RoundedPanel();
            this.lblTotalRoomsIcon = new System.Windows.Forms.Label();
            this.lblTotalRoomsTitle = new System.Windows.Forms.Label();
            this.lblTotalRoomsValue = new System.Windows.Forms.Label();
            this.progressTotalRooms = new WinFormsApp2.Controls.SimpleProgressBar();
            this.pnlLightsOn = new WinFormsApp2.Controls.RoundedPanel();
            this.lblLightsOnIcon = new System.Windows.Forms.Label();
            this.lblLightsOnTitle = new System.Windows.Forms.Label();
            this.lblLightsOnValue = new System.Windows.Forms.Label();
            this.progressLightsOn = new WinFormsApp2.Controls.SimpleProgressBar();
            this.pnlLightsOff = new WinFormsApp2.Controls.RoundedPanel();
            this.lblLightsOffIcon = new System.Windows.Forms.Label();
            this.lblLightsOffTitle = new System.Windows.Forms.Label();
            this.lblLightsOffValue = new System.Windows.Forms.Label();
            this.progressLightsOff = new WinFormsApp2.Controls.SimpleProgressBar();
            this.pnlAvgBrightness = new WinFormsApp2.Controls.RoundedPanel();
            this.lblAvgBrightnessIcon = new System.Windows.Forms.Label();
            this.lblAvgBrightnessTitle = new System.Windows.Forms.Label();
            this.lblAvgBrightnessValue = new System.Windows.Forms.Label();
            this.progressAvgBrightness = new WinFormsApp2.Controls.SimpleProgressBar();
            this.pnlEnergy = new WinFormsApp2.Controls.RoundedPanel();
            this.lblEnergyIcon = new System.Windows.Forms.Label();
            this.lblEnergyTitle = new System.Windows.Forms.Label();
            this.lblEnergyValue = new System.Windows.Forms.Label();
            this.progressEnergy = new WinFormsApp2.Controls.SimpleProgressBar();
            this.pnlRoomBrightness = new WinFormsApp2.Controls.RoundedPanel();
            this.lblRoomBrightnessTitle = new System.Windows.Forms.Label();
            this.lblRoomBrightnessSubtitle = new System.Windows.Forms.Label();
            this.lblLivingRoomIcon = new System.Windows.Forms.Label();
            this.lblLivingRoomName = new System.Windows.Forms.Label();
            this.lblLivingRoomStatus = new System.Windows.Forms.Label();
            this.progressLivingRoom = new WinFormsApp2.Controls.SimpleProgressBar();
            this.lblLivingRoomValue = new System.Windows.Forms.Label();
            this.lblBedroomIcon = new System.Windows.Forms.Label();
            this.lblBedroomName = new System.Windows.Forms.Label();
            this.lblBedroomStatus = new System.Windows.Forms.Label();
            this.progressBedroom = new WinFormsApp2.Controls.SimpleProgressBar();
            this.lblBedroomValue = new System.Windows.Forms.Label();
            this.lblKitchenIcon = new System.Windows.Forms.Label();
            this.lblKitchenName = new System.Windows.Forms.Label();
            this.lblKitchenStatus = new System.Windows.Forms.Label();
            this.progressKitchen = new WinFormsApp2.Controls.SimpleProgressBar();
            this.lblKitchenValue = new System.Windows.Forms.Label();
            this.lblBathroomIcon = new System.Windows.Forms.Label();
            this.lblBathroomName = new System.Windows.Forms.Label();
            this.lblBathroomStatus = new System.Windows.Forms.Label();
            this.progressBathroom = new WinFormsApp2.Controls.SimpleProgressBar();
            this.lblBathroomValue = new System.Windows.Forms.Label();
            this.pnlTitleIcon.SuspendLayout();
            this.pnlTotalRooms.SuspendLayout();
            this.pnlLightsOn.SuspendLayout();
            this.pnlLightsOff.SuspendLayout();
            this.pnlAvgBrightness.SuspendLayout();
            this.pnlEnergy.SuspendLayout();
            this.pnlRoomBrightness.SuspendLayout();
            this.SuspendLayout();
            // 
            // pnlTitleIcon
            // 
            this.pnlTitleIcon.Controls.Add(this.lblTitleIcon);
            this.pnlTitleIcon.BackColor = System.Drawing.Color.Transparent;
            this.pnlTitleIcon.BorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(168)))), ((int)(((byte)(85)))), ((int)(((byte)(247)))));
            this.pnlTitleIcon.BorderRadius = 14;
            this.pnlTitleIcon.BorderThickness = 1F;
            this.pnlTitleIcon.FillColor = System.Drawing.Color.FromArgb(((int)(((byte)(27)))), ((int)(((byte)(21)))), ((int)(((byte)(56)))));
            this.pnlTitleIcon.Location = new System.Drawing.Point(24, 18);
            this.pnlTitleIcon.Padding = new System.Windows.Forms.Padding(0, 0, 0, 0);
            this.pnlTitleIcon.Size = new System.Drawing.Size(58, 58);
            this.pnlTitleIcon.Name = "pnlTitleIcon";
            this.pnlTitleIcon.TabIndex = 0;
            // 
            // lblTitleIcon
            // 
            this.lblTitleIcon.AutoSize = true;
            this.lblTitleIcon.BackColor = System.Drawing.Color.Transparent;
            this.lblTitleIcon.Font = new System.Drawing.Font("Segoe MDL2 Assets", 22F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblTitleIcon.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(192)))), ((int)(((byte)(132)))), ((int)(((byte)(252)))));
            this.lblTitleIcon.Location = new System.Drawing.Point(12, 13);
            this.lblTitleIcon.Size = new System.Drawing.Size(41, 45);
            this.lblTitleIcon.Text = "\uE9D2";
            this.lblTitleIcon.UseMnemonic = false;
            this.lblTitleIcon.Name = "lblTitleIcon";
            this.lblTitleIcon.TabIndex = 0;
            // 
            // lblTitle
            // 
            this.lblTitle.AutoSize = true;
            this.lblTitle.BackColor = System.Drawing.Color.Transparent;
            this.lblTitle.Font = new System.Drawing.Font("Segoe UI", 20F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.lblTitle.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.lblTitle.Location = new System.Drawing.Point(94, 14);
            this.lblTitle.Size = new System.Drawing.Size(130, 42);
            this.lblTitle.Text = "Overview";
            this.lblTitle.UseMnemonic = false;
            this.lblTitle.Name = "lblTitle";
            this.lblTitle.TabIndex = 1;
            // 
            // lblSubtitle
            // 
            this.lblSubtitle.AutoSize = true;
            this.lblSubtitle.BackColor = System.Drawing.Color.Transparent;
            this.lblSubtitle.Font = new System.Drawing.Font("Segoe UI", 10F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblSubtitle.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(165)))), ((int)(((byte)(161)))), ((int)(((byte)(194)))));
            this.lblSubtitle.Location = new System.Drawing.Point(97, 54);
            this.lblSubtitle.Size = new System.Drawing.Size(243, 23);
            this.lblSubtitle.Text = "A quick summary of your smart home";
            this.lblSubtitle.UseMnemonic = false;
            this.lblSubtitle.Name = "lblSubtitle";
            this.lblSubtitle.TabIndex = 2;
            // 
            // pnlTotalRooms
            // 
            this.pnlTotalRooms.Controls.Add(this.lblTotalRoomsIcon);
            this.pnlTotalRooms.Controls.Add(this.lblTotalRoomsTitle);
            this.pnlTotalRooms.Controls.Add(this.lblTotalRoomsValue);
            this.pnlTotalRooms.Controls.Add(this.progressTotalRooms);
            this.pnlTotalRooms.BackColor = System.Drawing.Color.Transparent;
            this.pnlTotalRooms.BorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(56)))), ((int)(((byte)(43)))), ((int)(((byte)(99)))));
            this.pnlTotalRooms.BorderRadius = 16;
            this.pnlTotalRooms.BorderThickness = 1F;
            this.pnlTotalRooms.FillColor = System.Drawing.Color.FromArgb(((int)(((byte)(27)))), ((int)(((byte)(21)))), ((int)(((byte)(56)))));
            this.pnlTotalRooms.Location = new System.Drawing.Point(24, 100);
            this.pnlTotalRooms.Padding = new System.Windows.Forms.Padding(0, 0, 0, 0);
            this.pnlTotalRooms.Size = new System.Drawing.Size(208, 150);
            this.pnlTotalRooms.Name = "pnlTotalRooms";
            this.pnlTotalRooms.TabIndex = 3;
            // 
            // lblTotalRoomsIcon
            // 
            this.lblTotalRoomsIcon.AutoSize = true;
            this.lblTotalRoomsIcon.BackColor = System.Drawing.Color.Transparent;
            this.lblTotalRoomsIcon.Font = new System.Drawing.Font("Segoe MDL2 Assets", 18F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblTotalRoomsIcon.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(192)))), ((int)(((byte)(132)))), ((int)(((byte)(252)))));
            this.lblTotalRoomsIcon.Location = new System.Drawing.Point(18, 18);
            this.lblTotalRoomsIcon.Size = new System.Drawing.Size(34, 38);
            this.lblTotalRoomsIcon.Text = "\uF0E2";
            this.lblTotalRoomsIcon.UseMnemonic = false;
            this.lblTotalRoomsIcon.Name = "lblTotalRoomsIcon";
            this.lblTotalRoomsIcon.TabIndex = 0;
            // 
            // lblTotalRoomsTitle
            // 
            this.lblTotalRoomsTitle.AutoSize = true;
            this.lblTotalRoomsTitle.BackColor = System.Drawing.Color.Transparent;
            this.lblTotalRoomsTitle.Font = new System.Drawing.Font("Segoe UI", 9.5F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblTotalRoomsTitle.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(165)))), ((int)(((byte)(161)))), ((int)(((byte)(194)))));
            this.lblTotalRoomsTitle.Location = new System.Drawing.Point(18, 56);
            this.lblTotalRoomsTitle.Size = new System.Drawing.Size(79, 22);
            this.lblTotalRoomsTitle.Text = "Total Rooms";
            this.lblTotalRoomsTitle.UseMnemonic = false;
            this.lblTotalRoomsTitle.Name = "lblTotalRoomsTitle";
            this.lblTotalRoomsTitle.TabIndex = 1;
            // 
            // lblTotalRoomsValue
            // 
            this.lblTotalRoomsValue.AutoSize = true;
            this.lblTotalRoomsValue.BackColor = System.Drawing.Color.Transparent;
            this.lblTotalRoomsValue.Font = new System.Drawing.Font("Segoe UI", 20F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.lblTotalRoomsValue.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.lblTotalRoomsValue.Location = new System.Drawing.Point(15, 78);
            this.lblTotalRoomsValue.Size = new System.Drawing.Size(21, 42);
            this.lblTotalRoomsValue.Text = "4";
            this.lblTotalRoomsValue.UseMnemonic = false;
            this.lblTotalRoomsValue.Name = "lblTotalRoomsValue";
            this.lblTotalRoomsValue.TabIndex = 2;
            // 
            // progressTotalRooms
            // 
            this.progressTotalRooms.BackColor = System.Drawing.Color.Transparent;
            this.progressTotalRooms.BarColor = System.Drawing.Color.FromArgb(((int)(((byte)(192)))), ((int)(((byte)(132)))), ((int)(((byte)(252)))));
            this.progressTotalRooms.Location = new System.Drawing.Point(18, 124);
            this.progressTotalRooms.Maximum = 100;
            this.progressTotalRooms.Size = new System.Drawing.Size(172, 8);
            this.progressTotalRooms.TrackColor = System.Drawing.Color.FromArgb(((int)(((byte)(42)))), ((int)(((byte)(33)))), ((int)(((byte)(86)))));
            this.progressTotalRooms.Value = 100;
            this.progressTotalRooms.Name = "progressTotalRooms";
            this.progressTotalRooms.TabIndex = 3;
            // 
            // pnlLightsOn
            // 
            this.pnlLightsOn.Controls.Add(this.lblLightsOnIcon);
            this.pnlLightsOn.Controls.Add(this.lblLightsOnTitle);
            this.pnlLightsOn.Controls.Add(this.lblLightsOnValue);
            this.pnlLightsOn.Controls.Add(this.progressLightsOn);
            this.pnlLightsOn.BackColor = System.Drawing.Color.Transparent;
            this.pnlLightsOn.BorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(56)))), ((int)(((byte)(43)))), ((int)(((byte)(99)))));
            this.pnlLightsOn.BorderRadius = 16;
            this.pnlLightsOn.BorderThickness = 1F;
            this.pnlLightsOn.FillColor = System.Drawing.Color.FromArgb(((int)(((byte)(27)))), ((int)(((byte)(21)))), ((int)(((byte)(56)))));
            this.pnlLightsOn.Location = new System.Drawing.Point(252, 100);
            this.pnlLightsOn.Padding = new System.Windows.Forms.Padding(0, 0, 0, 0);
            this.pnlLightsOn.Size = new System.Drawing.Size(208, 150);
            this.pnlLightsOn.Name = "pnlLightsOn";
            this.pnlLightsOn.TabIndex = 4;
            // 
            // lblLightsOnIcon
            // 
            this.lblLightsOnIcon.AutoSize = true;
            this.lblLightsOnIcon.BackColor = System.Drawing.Color.Transparent;
            this.lblLightsOnIcon.Font = new System.Drawing.Font("Segoe MDL2 Assets", 18F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblLightsOnIcon.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(34)))), ((int)(((byte)(230)))), ((int)(((byte)(168)))));
            this.lblLightsOnIcon.Location = new System.Drawing.Point(18, 18);
            this.lblLightsOnIcon.Size = new System.Drawing.Size(34, 38);
            this.lblLightsOnIcon.Text = "\uEA80";
            this.lblLightsOnIcon.UseMnemonic = false;
            this.lblLightsOnIcon.Name = "lblLightsOnIcon";
            this.lblLightsOnIcon.TabIndex = 0;
            // 
            // lblLightsOnTitle
            // 
            this.lblLightsOnTitle.AutoSize = true;
            this.lblLightsOnTitle.BackColor = System.Drawing.Color.Transparent;
            this.lblLightsOnTitle.Font = new System.Drawing.Font("Segoe UI", 9.5F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblLightsOnTitle.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(165)))), ((int)(((byte)(161)))), ((int)(((byte)(194)))));
            this.lblLightsOnTitle.Location = new System.Drawing.Point(18, 56);
            this.lblLightsOnTitle.Size = new System.Drawing.Size(65, 22);
            this.lblLightsOnTitle.Text = "Lights On";
            this.lblLightsOnTitle.UseMnemonic = false;
            this.lblLightsOnTitle.Name = "lblLightsOnTitle";
            this.lblLightsOnTitle.TabIndex = 1;
            // 
            // lblLightsOnValue
            // 
            this.lblLightsOnValue.AutoSize = true;
            this.lblLightsOnValue.BackColor = System.Drawing.Color.Transparent;
            this.lblLightsOnValue.Font = new System.Drawing.Font("Segoe UI", 20F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.lblLightsOnValue.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.lblLightsOnValue.Location = new System.Drawing.Point(15, 78);
            this.lblLightsOnValue.Size = new System.Drawing.Size(21, 42);
            this.lblLightsOnValue.Text = "3";
            this.lblLightsOnValue.UseMnemonic = false;
            this.lblLightsOnValue.Name = "lblLightsOnValue";
            this.lblLightsOnValue.TabIndex = 2;
            // 
            // progressLightsOn
            // 
            this.progressLightsOn.BackColor = System.Drawing.Color.Transparent;
            this.progressLightsOn.BarColor = System.Drawing.Color.FromArgb(((int)(((byte)(34)))), ((int)(((byte)(230)))), ((int)(((byte)(168)))));
            this.progressLightsOn.Location = new System.Drawing.Point(18, 124);
            this.progressLightsOn.Maximum = 100;
            this.progressLightsOn.Size = new System.Drawing.Size(172, 8);
            this.progressLightsOn.TrackColor = System.Drawing.Color.FromArgb(((int)(((byte)(42)))), ((int)(((byte)(33)))), ((int)(((byte)(86)))));
            this.progressLightsOn.Value = 75;
            this.progressLightsOn.Name = "progressLightsOn";
            this.progressLightsOn.TabIndex = 3;
            // 
            // pnlLightsOff
            // 
            this.pnlLightsOff.Controls.Add(this.lblLightsOffIcon);
            this.pnlLightsOff.Controls.Add(this.lblLightsOffTitle);
            this.pnlLightsOff.Controls.Add(this.lblLightsOffValue);
            this.pnlLightsOff.Controls.Add(this.progressLightsOff);
            this.pnlLightsOff.BackColor = System.Drawing.Color.Transparent;
            this.pnlLightsOff.BorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(56)))), ((int)(((byte)(43)))), ((int)(((byte)(99)))));
            this.pnlLightsOff.BorderRadius = 16;
            this.pnlLightsOff.BorderThickness = 1F;
            this.pnlLightsOff.FillColor = System.Drawing.Color.FromArgb(((int)(((byte)(27)))), ((int)(((byte)(21)))), ((int)(((byte)(56)))));
            this.pnlLightsOff.Location = new System.Drawing.Point(480, 100);
            this.pnlLightsOff.Padding = new System.Windows.Forms.Padding(0, 0, 0, 0);
            this.pnlLightsOff.Size = new System.Drawing.Size(208, 150);
            this.pnlLightsOff.Name = "pnlLightsOff";
            this.pnlLightsOff.TabIndex = 5;
            // 
            // lblLightsOffIcon
            // 
            this.lblLightsOffIcon.AutoSize = true;
            this.lblLightsOffIcon.BackColor = System.Drawing.Color.Transparent;
            this.lblLightsOffIcon.Font = new System.Drawing.Font("Segoe MDL2 Assets", 18F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblLightsOffIcon.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(165)))), ((int)(((byte)(161)))), ((int)(((byte)(194)))));
            this.lblLightsOffIcon.Location = new System.Drawing.Point(18, 18);
            this.lblLightsOffIcon.Size = new System.Drawing.Size(34, 38);
            this.lblLightsOffIcon.Text = "\uE7E8";
            this.lblLightsOffIcon.UseMnemonic = false;
            this.lblLightsOffIcon.Name = "lblLightsOffIcon";
            this.lblLightsOffIcon.TabIndex = 0;
            // 
            // lblLightsOffTitle
            // 
            this.lblLightsOffTitle.AutoSize = true;
            this.lblLightsOffTitle.BackColor = System.Drawing.Color.Transparent;
            this.lblLightsOffTitle.Font = new System.Drawing.Font("Segoe UI", 9.5F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblLightsOffTitle.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(165)))), ((int)(((byte)(161)))), ((int)(((byte)(194)))));
            this.lblLightsOffTitle.Location = new System.Drawing.Point(18, 56);
            this.lblLightsOffTitle.Size = new System.Drawing.Size(72, 22);
            this.lblLightsOffTitle.Text = "Lights Off";
            this.lblLightsOffTitle.UseMnemonic = false;
            this.lblLightsOffTitle.Name = "lblLightsOffTitle";
            this.lblLightsOffTitle.TabIndex = 1;
            // 
            // lblLightsOffValue
            // 
            this.lblLightsOffValue.AutoSize = true;
            this.lblLightsOffValue.BackColor = System.Drawing.Color.Transparent;
            this.lblLightsOffValue.Font = new System.Drawing.Font("Segoe UI", 20F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.lblLightsOffValue.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.lblLightsOffValue.Location = new System.Drawing.Point(15, 78);
            this.lblLightsOffValue.Size = new System.Drawing.Size(21, 42);
            this.lblLightsOffValue.Text = "1";
            this.lblLightsOffValue.UseMnemonic = false;
            this.lblLightsOffValue.Name = "lblLightsOffValue";
            this.lblLightsOffValue.TabIndex = 2;
            // 
            // progressLightsOff
            // 
            this.progressLightsOff.BackColor = System.Drawing.Color.Transparent;
            this.progressLightsOff.BarColor = System.Drawing.Color.FromArgb(((int)(((byte)(107)))), ((int)(((byte)(102)))), ((int)(((byte)(144)))));
            this.progressLightsOff.Location = new System.Drawing.Point(18, 124);
            this.progressLightsOff.Maximum = 100;
            this.progressLightsOff.Size = new System.Drawing.Size(172, 8);
            this.progressLightsOff.TrackColor = System.Drawing.Color.FromArgb(((int)(((byte)(42)))), ((int)(((byte)(33)))), ((int)(((byte)(86)))));
            this.progressLightsOff.Value = 25;
            this.progressLightsOff.Name = "progressLightsOff";
            this.progressLightsOff.TabIndex = 3;
            // 
            // pnlAvgBrightness
            // 
            this.pnlAvgBrightness.Controls.Add(this.lblAvgBrightnessIcon);
            this.pnlAvgBrightness.Controls.Add(this.lblAvgBrightnessTitle);
            this.pnlAvgBrightness.Controls.Add(this.lblAvgBrightnessValue);
            this.pnlAvgBrightness.Controls.Add(this.progressAvgBrightness);
            this.pnlAvgBrightness.BackColor = System.Drawing.Color.Transparent;
            this.pnlAvgBrightness.BorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(56)))), ((int)(((byte)(43)))), ((int)(((byte)(99)))));
            this.pnlAvgBrightness.BorderRadius = 16;
            this.pnlAvgBrightness.BorderThickness = 1F;
            this.pnlAvgBrightness.FillColor = System.Drawing.Color.FromArgb(((int)(((byte)(27)))), ((int)(((byte)(21)))), ((int)(((byte)(56)))));
            this.pnlAvgBrightness.Location = new System.Drawing.Point(708, 100);
            this.pnlAvgBrightness.Padding = new System.Windows.Forms.Padding(0, 0, 0, 0);
            this.pnlAvgBrightness.Size = new System.Drawing.Size(208, 150);
            this.pnlAvgBrightness.Name = "pnlAvgBrightness";
            this.pnlAvgBrightness.TabIndex = 6;
            // 
            // lblAvgBrightnessIcon
            // 
            this.lblAvgBrightnessIcon.AutoSize = true;
            this.lblAvgBrightnessIcon.BackColor = System.Drawing.Color.Transparent;
            this.lblAvgBrightnessIcon.Font = new System.Drawing.Font("Segoe MDL2 Assets", 18F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblAvgBrightnessIcon.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(250)))), ((int)(((byte)(204)))), ((int)(((byte)(21)))));
            this.lblAvgBrightnessIcon.Location = new System.Drawing.Point(18, 18);
            this.lblAvgBrightnessIcon.Size = new System.Drawing.Size(34, 38);
            this.lblAvgBrightnessIcon.Text = "\uE706";
            this.lblAvgBrightnessIcon.UseMnemonic = false;
            this.lblAvgBrightnessIcon.Name = "lblAvgBrightnessIcon";
            this.lblAvgBrightnessIcon.TabIndex = 0;
            // 
            // lblAvgBrightnessTitle
            // 
            this.lblAvgBrightnessTitle.AutoSize = true;
            this.lblAvgBrightnessTitle.BackColor = System.Drawing.Color.Transparent;
            this.lblAvgBrightnessTitle.Font = new System.Drawing.Font("Segoe UI", 9.5F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblAvgBrightnessTitle.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(165)))), ((int)(((byte)(161)))), ((int)(((byte)(194)))));
            this.lblAvgBrightnessTitle.Location = new System.Drawing.Point(18, 56);
            this.lblAvgBrightnessTitle.Size = new System.Drawing.Size(125, 22);
            this.lblAvgBrightnessTitle.Text = "Average Brightness";
            this.lblAvgBrightnessTitle.UseMnemonic = false;
            this.lblAvgBrightnessTitle.Name = "lblAvgBrightnessTitle";
            this.lblAvgBrightnessTitle.TabIndex = 1;
            // 
            // lblAvgBrightnessValue
            // 
            this.lblAvgBrightnessValue.AutoSize = true;
            this.lblAvgBrightnessValue.BackColor = System.Drawing.Color.Transparent;
            this.lblAvgBrightnessValue.Font = new System.Drawing.Font("Segoe UI", 20F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.lblAvgBrightnessValue.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.lblAvgBrightnessValue.Location = new System.Drawing.Point(15, 78);
            this.lblAvgBrightnessValue.Size = new System.Drawing.Size(52, 42);
            this.lblAvgBrightnessValue.Text = "54%";
            this.lblAvgBrightnessValue.UseMnemonic = false;
            this.lblAvgBrightnessValue.Name = "lblAvgBrightnessValue";
            this.lblAvgBrightnessValue.TabIndex = 2;
            // 
            // progressAvgBrightness
            // 
            this.progressAvgBrightness.BackColor = System.Drawing.Color.Transparent;
            this.progressAvgBrightness.BarColor = System.Drawing.Color.FromArgb(((int)(((byte)(124)))), ((int)(((byte)(58)))), ((int)(((byte)(237)))));
            this.progressAvgBrightness.Location = new System.Drawing.Point(18, 124);
            this.progressAvgBrightness.Maximum = 100;
            this.progressAvgBrightness.Size = new System.Drawing.Size(172, 8);
            this.progressAvgBrightness.TrackColor = System.Drawing.Color.FromArgb(((int)(((byte)(42)))), ((int)(((byte)(33)))), ((int)(((byte)(86)))));
            this.progressAvgBrightness.Value = 54;
            this.progressAvgBrightness.Name = "progressAvgBrightness";
            this.progressAvgBrightness.TabIndex = 3;
            // 
            // pnlEnergy
            // 
            this.pnlEnergy.Controls.Add(this.lblEnergyIcon);
            this.pnlEnergy.Controls.Add(this.lblEnergyTitle);
            this.pnlEnergy.Controls.Add(this.lblEnergyValue);
            this.pnlEnergy.Controls.Add(this.progressEnergy);
            this.pnlEnergy.BackColor = System.Drawing.Color.Transparent;
            this.pnlEnergy.BorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(56)))), ((int)(((byte)(43)))), ((int)(((byte)(99)))));
            this.pnlEnergy.BorderRadius = 16;
            this.pnlEnergy.BorderThickness = 1F;
            this.pnlEnergy.FillColor = System.Drawing.Color.FromArgb(((int)(((byte)(27)))), ((int)(((byte)(21)))), ((int)(((byte)(56)))));
            this.pnlEnergy.Location = new System.Drawing.Point(936, 100);
            this.pnlEnergy.Padding = new System.Windows.Forms.Padding(0, 0, 0, 0);
            this.pnlEnergy.Size = new System.Drawing.Size(208, 150);
            this.pnlEnergy.Name = "pnlEnergy";
            this.pnlEnergy.TabIndex = 7;
            // 
            // lblEnergyIcon
            // 
            this.lblEnergyIcon.AutoSize = true;
            this.lblEnergyIcon.BackColor = System.Drawing.Color.Transparent;
            this.lblEnergyIcon.Font = new System.Drawing.Font("Segoe MDL2 Assets", 18F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblEnergyIcon.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(249)))), ((int)(((byte)(115)))), ((int)(((byte)(22)))));
            this.lblEnergyIcon.Location = new System.Drawing.Point(18, 18);
            this.lblEnergyIcon.Size = new System.Drawing.Size(34, 38);
            this.lblEnergyIcon.Text = "\uE945";
            this.lblEnergyIcon.UseMnemonic = false;
            this.lblEnergyIcon.Name = "lblEnergyIcon";
            this.lblEnergyIcon.TabIndex = 0;
            // 
            // lblEnergyTitle
            // 
            this.lblEnergyTitle.AutoSize = true;
            this.lblEnergyTitle.BackColor = System.Drawing.Color.Transparent;
            this.lblEnergyTitle.Font = new System.Drawing.Font("Segoe UI", 9.5F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblEnergyTitle.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(165)))), ((int)(((byte)(161)))), ((int)(((byte)(194)))));
            this.lblEnergyTitle.Location = new System.Drawing.Point(18, 56);
            this.lblEnergyTitle.Size = new System.Drawing.Size(112, 22);
            this.lblEnergyTitle.Text = "Estimated Energy";
            this.lblEnergyTitle.UseMnemonic = false;
            this.lblEnergyTitle.Name = "lblEnergyTitle";
            this.lblEnergyTitle.TabIndex = 1;
            // 
            // lblEnergyValue
            // 
            this.lblEnergyValue.AutoSize = true;
            this.lblEnergyValue.BackColor = System.Drawing.Color.Transparent;
            this.lblEnergyValue.Font = new System.Drawing.Font("Segoe UI", 20F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.lblEnergyValue.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.lblEnergyValue.Location = new System.Drawing.Point(15, 78);
            this.lblEnergyValue.Size = new System.Drawing.Size(84, 42);
            this.lblEnergyValue.Text = "129 W";
            this.lblEnergyValue.UseMnemonic = false;
            this.lblEnergyValue.Name = "lblEnergyValue";
            this.lblEnergyValue.TabIndex = 2;
            // 
            // progressEnergy
            // 
            this.progressEnergy.BackColor = System.Drawing.Color.Transparent;
            this.progressEnergy.BarColor = System.Drawing.Color.FromArgb(((int)(((byte)(249)))), ((int)(((byte)(115)))), ((int)(((byte)(22)))));
            this.progressEnergy.Location = new System.Drawing.Point(18, 124);
            this.progressEnergy.Maximum = 100;
            this.progressEnergy.Size = new System.Drawing.Size(172, 8);
            this.progressEnergy.TrackColor = System.Drawing.Color.FromArgb(((int)(((byte)(42)))), ((int)(((byte)(33)))), ((int)(((byte)(86)))));
            this.progressEnergy.Value = 54;
            this.progressEnergy.Name = "progressEnergy";
            this.progressEnergy.TabIndex = 3;
            // 
            // pnlRoomBrightness
            // 
            this.pnlRoomBrightness.Controls.Add(this.lblRoomBrightnessTitle);
            this.pnlRoomBrightness.Controls.Add(this.lblRoomBrightnessSubtitle);
            this.pnlRoomBrightness.Controls.Add(this.lblLivingRoomIcon);
            this.pnlRoomBrightness.Controls.Add(this.lblLivingRoomName);
            this.pnlRoomBrightness.Controls.Add(this.lblLivingRoomStatus);
            this.pnlRoomBrightness.Controls.Add(this.progressLivingRoom);
            this.pnlRoomBrightness.Controls.Add(this.lblLivingRoomValue);
            this.pnlRoomBrightness.Controls.Add(this.lblBedroomIcon);
            this.pnlRoomBrightness.Controls.Add(this.lblBedroomName);
            this.pnlRoomBrightness.Controls.Add(this.lblBedroomStatus);
            this.pnlRoomBrightness.Controls.Add(this.progressBedroom);
            this.pnlRoomBrightness.Controls.Add(this.lblBedroomValue);
            this.pnlRoomBrightness.Controls.Add(this.lblKitchenIcon);
            this.pnlRoomBrightness.Controls.Add(this.lblKitchenName);
            this.pnlRoomBrightness.Controls.Add(this.lblKitchenStatus);
            this.pnlRoomBrightness.Controls.Add(this.progressKitchen);
            this.pnlRoomBrightness.Controls.Add(this.lblKitchenValue);
            this.pnlRoomBrightness.Controls.Add(this.lblBathroomIcon);
            this.pnlRoomBrightness.Controls.Add(this.lblBathroomName);
            this.pnlRoomBrightness.Controls.Add(this.lblBathroomStatus);
            this.pnlRoomBrightness.Controls.Add(this.progressBathroom);
            this.pnlRoomBrightness.Controls.Add(this.lblBathroomValue);
            this.pnlRoomBrightness.BackColor = System.Drawing.Color.Transparent;
            this.pnlRoomBrightness.BorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(56)))), ((int)(((byte)(43)))), ((int)(((byte)(99)))));
            this.pnlRoomBrightness.BorderRadius = 16;
            this.pnlRoomBrightness.BorderThickness = 1F;
            this.pnlRoomBrightness.FillColor = System.Drawing.Color.FromArgb(((int)(((byte)(27)))), ((int)(((byte)(21)))), ((int)(((byte)(56)))));
            this.pnlRoomBrightness.Location = new System.Drawing.Point(24, 272);
            this.pnlRoomBrightness.Padding = new System.Windows.Forms.Padding(0, 0, 0, 0);
            this.pnlRoomBrightness.Size = new System.Drawing.Size(1122, 300);
            this.pnlRoomBrightness.Name = "pnlRoomBrightness";
            this.pnlRoomBrightness.TabIndex = 8;
            // 
            // lblRoomBrightnessTitle
            // 
            this.lblRoomBrightnessTitle.AutoSize = true;
            this.lblRoomBrightnessTitle.BackColor = System.Drawing.Color.Transparent;
            this.lblRoomBrightnessTitle.Font = new System.Drawing.Font("Segoe UI", 12F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.lblRoomBrightnessTitle.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.lblRoomBrightnessTitle.Location = new System.Drawing.Point(20, 16);
            this.lblRoomBrightnessTitle.Size = new System.Drawing.Size(146, 26);
            this.lblRoomBrightnessTitle.Text = "Room Brightness";
            this.lblRoomBrightnessTitle.UseMnemonic = false;
            this.lblRoomBrightnessTitle.Name = "lblRoomBrightnessTitle";
            this.lblRoomBrightnessTitle.TabIndex = 0;
            // 
            // lblRoomBrightnessSubtitle
            // 
            this.lblRoomBrightnessSubtitle.AutoSize = true;
            this.lblRoomBrightnessSubtitle.BackColor = System.Drawing.Color.Transparent;
            this.lblRoomBrightnessSubtitle.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblRoomBrightnessSubtitle.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(165)))), ((int)(((byte)(161)))), ((int)(((byte)(194)))));
            this.lblRoomBrightnessSubtitle.Location = new System.Drawing.Point(21, 42);
            this.lblRoomBrightnessSubtitle.Size = new System.Drawing.Size(207, 21);
            this.lblRoomBrightnessSubtitle.Text = "Current brightness of every room";
            this.lblRoomBrightnessSubtitle.UseMnemonic = false;
            this.lblRoomBrightnessSubtitle.Name = "lblRoomBrightnessSubtitle";
            this.lblRoomBrightnessSubtitle.TabIndex = 1;
            // 
            // lblLivingRoomIcon
            // 
            this.lblLivingRoomIcon.AutoSize = true;
            this.lblLivingRoomIcon.BackColor = System.Drawing.Color.Transparent;
            this.lblLivingRoomIcon.Font = new System.Drawing.Font("Segoe MDL2 Assets", 13F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblLivingRoomIcon.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(192)))), ((int)(((byte)(132)))), ((int)(((byte)(252)))));
            this.lblLivingRoomIcon.Location = new System.Drawing.Point(22, 86);
            this.lblLivingRoomIcon.Size = new System.Drawing.Size(24, 28);
            this.lblLivingRoomIcon.Text = "\uE7F4";
            this.lblLivingRoomIcon.UseMnemonic = false;
            this.lblLivingRoomIcon.Name = "lblLivingRoomIcon";
            this.lblLivingRoomIcon.TabIndex = 2;
            // 
            // lblLivingRoomName
            // 
            this.lblLivingRoomName.AutoSize = true;
            this.lblLivingRoomName.BackColor = System.Drawing.Color.Transparent;
            this.lblLivingRoomName.Font = new System.Drawing.Font("Segoe UI", 10.5F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.lblLivingRoomName.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.lblLivingRoomName.Location = new System.Drawing.Point(50, 84);
            this.lblLivingRoomName.Size = new System.Drawing.Size(96, 23);
            this.lblLivingRoomName.Text = "Living Room";
            this.lblLivingRoomName.UseMnemonic = false;
            this.lblLivingRoomName.Name = "lblLivingRoomName";
            this.lblLivingRoomName.TabIndex = 3;
            // 
            // lblLivingRoomStatus
            // 
            this.lblLivingRoomStatus.AutoSize = true;
            this.lblLivingRoomStatus.BackColor = System.Drawing.Color.Transparent;
            this.lblLivingRoomStatus.Font = new System.Drawing.Font("Segoe UI", 9.5F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.lblLivingRoomStatus.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(34)))), ((int)(((byte)(230)))), ((int)(((byte)(168)))));
            this.lblLivingRoomStatus.Location = new System.Drawing.Point(210, 85);
            this.lblLivingRoomStatus.Size = new System.Drawing.Size(20, 22);
            this.lblLivingRoomStatus.Text = "On";
            this.lblLivingRoomStatus.UseMnemonic = false;
            this.lblLivingRoomStatus.Name = "lblLivingRoomStatus";
            this.lblLivingRoomStatus.TabIndex = 4;
            // 
            // progressLivingRoom
            // 
            this.progressLivingRoom.BackColor = System.Drawing.Color.Transparent;
            this.progressLivingRoom.BarColor = System.Drawing.Color.FromArgb(((int)(((byte)(124)))), ((int)(((byte)(58)))), ((int)(((byte)(237)))));
            this.progressLivingRoom.Location = new System.Drawing.Point(290, 91);
            this.progressLivingRoom.Maximum = 100;
            this.progressLivingRoom.Size = new System.Drawing.Size(700, 10);
            this.progressLivingRoom.TrackColor = System.Drawing.Color.FromArgb(((int)(((byte)(42)))), ((int)(((byte)(33)))), ((int)(((byte)(86)))));
            this.progressLivingRoom.Value = 75;
            this.progressLivingRoom.Name = "progressLivingRoom";
            this.progressLivingRoom.TabIndex = 5;
            // 
            // lblLivingRoomValue
            // 
            this.lblLivingRoomValue.AutoSize = false;
            this.lblLivingRoomValue.BackColor = System.Drawing.Color.Transparent;
            this.lblLivingRoomValue.Font = new System.Drawing.Font("Segoe UI", 10.5F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.lblLivingRoomValue.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.lblLivingRoomValue.Location = new System.Drawing.Point(1010, 84);
            this.lblLivingRoomValue.Size = new System.Drawing.Size(90, 24);
            this.lblLivingRoomValue.Text = "75%";
            this.lblLivingRoomValue.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
            this.lblLivingRoomValue.UseMnemonic = false;
            this.lblLivingRoomValue.Name = "lblLivingRoomValue";
            this.lblLivingRoomValue.TabIndex = 6;
            // 
            // lblBedroomIcon
            // 
            this.lblBedroomIcon.AutoSize = true;
            this.lblBedroomIcon.BackColor = System.Drawing.Color.Transparent;
            this.lblBedroomIcon.Font = new System.Drawing.Font("Segoe MDL2 Assets", 13F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblBedroomIcon.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(192)))), ((int)(((byte)(132)))), ((int)(((byte)(252)))));
            this.lblBedroomIcon.Location = new System.Drawing.Point(22, 138);
            this.lblBedroomIcon.Size = new System.Drawing.Size(24, 28);
            this.lblBedroomIcon.Text = "\uE708";
            this.lblBedroomIcon.UseMnemonic = false;
            this.lblBedroomIcon.Name = "lblBedroomIcon";
            this.lblBedroomIcon.TabIndex = 7;
            // 
            // lblBedroomName
            // 
            this.lblBedroomName.AutoSize = true;
            this.lblBedroomName.BackColor = System.Drawing.Color.Transparent;
            this.lblBedroomName.Font = new System.Drawing.Font("Segoe UI", 10.5F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.lblBedroomName.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.lblBedroomName.Location = new System.Drawing.Point(50, 136);
            this.lblBedroomName.Size = new System.Drawing.Size(63, 23);
            this.lblBedroomName.Text = "Bedroom";
            this.lblBedroomName.UseMnemonic = false;
            this.lblBedroomName.Name = "lblBedroomName";
            this.lblBedroomName.TabIndex = 8;
            // 
            // lblBedroomStatus
            // 
            this.lblBedroomStatus.AutoSize = true;
            this.lblBedroomStatus.BackColor = System.Drawing.Color.Transparent;
            this.lblBedroomStatus.Font = new System.Drawing.Font("Segoe UI", 9.5F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.lblBedroomStatus.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(34)))), ((int)(((byte)(230)))), ((int)(((byte)(168)))));
            this.lblBedroomStatus.Location = new System.Drawing.Point(210, 137);
            this.lblBedroomStatus.Size = new System.Drawing.Size(20, 22);
            this.lblBedroomStatus.Text = "On";
            this.lblBedroomStatus.UseMnemonic = false;
            this.lblBedroomStatus.Name = "lblBedroomStatus";
            this.lblBedroomStatus.TabIndex = 9;
            // 
            // progressBedroom
            // 
            this.progressBedroom.BackColor = System.Drawing.Color.Transparent;
            this.progressBedroom.BarColor = System.Drawing.Color.FromArgb(((int)(((byte)(124)))), ((int)(((byte)(58)))), ((int)(((byte)(237)))));
            this.progressBedroom.Location = new System.Drawing.Point(290, 143);
            this.progressBedroom.Maximum = 100;
            this.progressBedroom.Size = new System.Drawing.Size(700, 10);
            this.progressBedroom.TrackColor = System.Drawing.Color.FromArgb(((int)(((byte)(42)))), ((int)(((byte)(33)))), ((int)(((byte)(86)))));
            this.progressBedroom.Value = 60;
            this.progressBedroom.Name = "progressBedroom";
            this.progressBedroom.TabIndex = 10;
            // 
            // lblBedroomValue
            // 
            this.lblBedroomValue.AutoSize = false;
            this.lblBedroomValue.BackColor = System.Drawing.Color.Transparent;
            this.lblBedroomValue.Font = new System.Drawing.Font("Segoe UI", 10.5F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.lblBedroomValue.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.lblBedroomValue.Location = new System.Drawing.Point(1010, 136);
            this.lblBedroomValue.Size = new System.Drawing.Size(90, 24);
            this.lblBedroomValue.Text = "60%";
            this.lblBedroomValue.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
            this.lblBedroomValue.UseMnemonic = false;
            this.lblBedroomValue.Name = "lblBedroomValue";
            this.lblBedroomValue.TabIndex = 11;
            // 
            // lblKitchenIcon
            // 
            this.lblKitchenIcon.AutoSize = true;
            this.lblKitchenIcon.BackColor = System.Drawing.Color.Transparent;
            this.lblKitchenIcon.Font = new System.Drawing.Font("Segoe MDL2 Assets", 13F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblKitchenIcon.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(192)))), ((int)(((byte)(132)))), ((int)(((byte)(252)))));
            this.lblKitchenIcon.Location = new System.Drawing.Point(22, 190);
            this.lblKitchenIcon.Size = new System.Drawing.Size(24, 28);
            this.lblKitchenIcon.Text = "\uED56";
            this.lblKitchenIcon.UseMnemonic = false;
            this.lblKitchenIcon.Name = "lblKitchenIcon";
            this.lblKitchenIcon.TabIndex = 12;
            // 
            // lblKitchenName
            // 
            this.lblKitchenName.AutoSize = true;
            this.lblKitchenName.BackColor = System.Drawing.Color.Transparent;
            this.lblKitchenName.Font = new System.Drawing.Font("Segoe UI", 10.5F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.lblKitchenName.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.lblKitchenName.Location = new System.Drawing.Point(50, 188);
            this.lblKitchenName.Size = new System.Drawing.Size(63, 23);
            this.lblKitchenName.Text = "Kitchen";
            this.lblKitchenName.UseMnemonic = false;
            this.lblKitchenName.Name = "lblKitchenName";
            this.lblKitchenName.TabIndex = 13;
            // 
            // lblKitchenStatus
            // 
            this.lblKitchenStatus.AutoSize = true;
            this.lblKitchenStatus.BackColor = System.Drawing.Color.Transparent;
            this.lblKitchenStatus.Font = new System.Drawing.Font("Segoe UI", 9.5F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.lblKitchenStatus.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(34)))), ((int)(((byte)(230)))), ((int)(((byte)(168)))));
            this.lblKitchenStatus.Location = new System.Drawing.Point(210, 189);
            this.lblKitchenStatus.Size = new System.Drawing.Size(20, 22);
            this.lblKitchenStatus.Text = "On";
            this.lblKitchenStatus.UseMnemonic = false;
            this.lblKitchenStatus.Name = "lblKitchenStatus";
            this.lblKitchenStatus.TabIndex = 14;
            // 
            // progressKitchen
            // 
            this.progressKitchen.BackColor = System.Drawing.Color.Transparent;
            this.progressKitchen.BarColor = System.Drawing.Color.FromArgb(((int)(((byte)(124)))), ((int)(((byte)(58)))), ((int)(((byte)(237)))));
            this.progressKitchen.Location = new System.Drawing.Point(290, 195);
            this.progressKitchen.Maximum = 100;
            this.progressKitchen.Size = new System.Drawing.Size(700, 10);
            this.progressKitchen.TrackColor = System.Drawing.Color.FromArgb(((int)(((byte)(42)))), ((int)(((byte)(33)))), ((int)(((byte)(86)))));
            this.progressKitchen.Value = 80;
            this.progressKitchen.Name = "progressKitchen";
            this.progressKitchen.TabIndex = 15;
            // 
            // lblKitchenValue
            // 
            this.lblKitchenValue.AutoSize = false;
            this.lblKitchenValue.BackColor = System.Drawing.Color.Transparent;
            this.lblKitchenValue.Font = new System.Drawing.Font("Segoe UI", 10.5F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.lblKitchenValue.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.lblKitchenValue.Location = new System.Drawing.Point(1010, 188);
            this.lblKitchenValue.Size = new System.Drawing.Size(90, 24);
            this.lblKitchenValue.Text = "80%";
            this.lblKitchenValue.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
            this.lblKitchenValue.UseMnemonic = false;
            this.lblKitchenValue.Name = "lblKitchenValue";
            this.lblKitchenValue.TabIndex = 16;
            // 
            // lblBathroomIcon
            // 
            this.lblBathroomIcon.AutoSize = true;
            this.lblBathroomIcon.BackColor = System.Drawing.Color.Transparent;
            this.lblBathroomIcon.Font = new System.Drawing.Font("Segoe MDL2 Assets", 13F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblBathroomIcon.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(192)))), ((int)(((byte)(132)))), ((int)(((byte)(252)))));
            this.lblBathroomIcon.Location = new System.Drawing.Point(22, 242);
            this.lblBathroomIcon.Size = new System.Drawing.Size(24, 28);
            this.lblBathroomIcon.Text = "\uEB42";
            this.lblBathroomIcon.UseMnemonic = false;
            this.lblBathroomIcon.Name = "lblBathroomIcon";
            this.lblBathroomIcon.TabIndex = 17;
            // 
            // lblBathroomName
            // 
            this.lblBathroomName.AutoSize = true;
            this.lblBathroomName.BackColor = System.Drawing.Color.Transparent;
            this.lblBathroomName.Font = new System.Drawing.Font("Segoe UI", 10.5F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.lblBathroomName.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.lblBathroomName.Location = new System.Drawing.Point(50, 240);
            this.lblBathroomName.Size = new System.Drawing.Size(71, 23);
            this.lblBathroomName.Text = "Bathroom";
            this.lblBathroomName.UseMnemonic = false;
            this.lblBathroomName.Name = "lblBathroomName";
            this.lblBathroomName.TabIndex = 18;
            // 
            // lblBathroomStatus
            // 
            this.lblBathroomStatus.AutoSize = true;
            this.lblBathroomStatus.BackColor = System.Drawing.Color.Transparent;
            this.lblBathroomStatus.Font = new System.Drawing.Font("Segoe UI", 9.5F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.lblBathroomStatus.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(165)))), ((int)(((byte)(161)))), ((int)(((byte)(194)))));
            this.lblBathroomStatus.Location = new System.Drawing.Point(210, 241);
            this.lblBathroomStatus.Size = new System.Drawing.Size(28, 22);
            this.lblBathroomStatus.Text = "Off";
            this.lblBathroomStatus.UseMnemonic = false;
            this.lblBathroomStatus.Name = "lblBathroomStatus";
            this.lblBathroomStatus.TabIndex = 19;
            // 
            // progressBathroom
            // 
            this.progressBathroom.BackColor = System.Drawing.Color.Transparent;
            this.progressBathroom.BarColor = System.Drawing.Color.FromArgb(((int)(((byte)(124)))), ((int)(((byte)(58)))), ((int)(((byte)(237)))));
            this.progressBathroom.Location = new System.Drawing.Point(290, 247);
            this.progressBathroom.Maximum = 100;
            this.progressBathroom.Size = new System.Drawing.Size(700, 10);
            this.progressBathroom.TrackColor = System.Drawing.Color.FromArgb(((int)(((byte)(42)))), ((int)(((byte)(33)))), ((int)(((byte)(86)))));
            this.progressBathroom.Value = 0;
            this.progressBathroom.Name = "progressBathroom";
            this.progressBathroom.TabIndex = 20;
            // 
            // lblBathroomValue
            // 
            this.lblBathroomValue.AutoSize = false;
            this.lblBathroomValue.BackColor = System.Drawing.Color.Transparent;
            this.lblBathroomValue.Font = new System.Drawing.Font("Segoe UI", 10.5F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.lblBathroomValue.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.lblBathroomValue.Location = new System.Drawing.Point(1010, 240);
            this.lblBathroomValue.Size = new System.Drawing.Size(90, 24);
            this.lblBathroomValue.Text = "0%";
            this.lblBathroomValue.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
            this.lblBathroomValue.UseMnemonic = false;
            this.lblBathroomValue.Name = "lblBathroomValue";
            this.lblBathroomValue.TabIndex = 21;
            // 
            // OverviewUserControl
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(9)))), ((int)(((byte)(8)))), ((int)(((byte)(23)))));
            this.Controls.Add(this.pnlTitleIcon);
            this.Controls.Add(this.lblTitle);
            this.Controls.Add(this.lblSubtitle);
            this.Controls.Add(this.pnlTotalRooms);
            this.Controls.Add(this.pnlLightsOn);
            this.Controls.Add(this.pnlLightsOff);
            this.Controls.Add(this.pnlAvgBrightness);
            this.Controls.Add(this.pnlEnergy);
            this.Controls.Add(this.pnlRoomBrightness);
            this.Size = new System.Drawing.Size(1170, 750);
            this.Name = "OverviewUserControl";
            this.pnlTitleIcon.ResumeLayout(false);
            this.pnlTitleIcon.PerformLayout();
            this.pnlTotalRooms.ResumeLayout(false);
            this.pnlTotalRooms.PerformLayout();
            this.pnlLightsOn.ResumeLayout(false);
            this.pnlLightsOn.PerformLayout();
            this.pnlLightsOff.ResumeLayout(false);
            this.pnlLightsOff.PerformLayout();
            this.pnlAvgBrightness.ResumeLayout(false);
            this.pnlAvgBrightness.PerformLayout();
            this.pnlEnergy.ResumeLayout(false);
            this.pnlEnergy.PerformLayout();
            this.pnlRoomBrightness.ResumeLayout(false);
            this.pnlRoomBrightness.PerformLayout();
            this.ResumeLayout(false);
            this.PerformLayout();

        }

        #endregion

        private WinFormsApp2.Controls.RoundedPanel pnlTitleIcon;
        private System.Windows.Forms.Label lblTitleIcon;
        private System.Windows.Forms.Label lblTitle;
        private System.Windows.Forms.Label lblSubtitle;
        private WinFormsApp2.Controls.RoundedPanel pnlTotalRooms;
        private System.Windows.Forms.Label lblTotalRoomsIcon;
        private System.Windows.Forms.Label lblTotalRoomsTitle;
        private System.Windows.Forms.Label lblTotalRoomsValue;
        private WinFormsApp2.Controls.SimpleProgressBar progressTotalRooms;
        private WinFormsApp2.Controls.RoundedPanel pnlLightsOn;
        private System.Windows.Forms.Label lblLightsOnIcon;
        private System.Windows.Forms.Label lblLightsOnTitle;
        private System.Windows.Forms.Label lblLightsOnValue;
        private WinFormsApp2.Controls.SimpleProgressBar progressLightsOn;
        private WinFormsApp2.Controls.RoundedPanel pnlLightsOff;
        private System.Windows.Forms.Label lblLightsOffIcon;
        private System.Windows.Forms.Label lblLightsOffTitle;
        private System.Windows.Forms.Label lblLightsOffValue;
        private WinFormsApp2.Controls.SimpleProgressBar progressLightsOff;
        private WinFormsApp2.Controls.RoundedPanel pnlAvgBrightness;
        private System.Windows.Forms.Label lblAvgBrightnessIcon;
        private System.Windows.Forms.Label lblAvgBrightnessTitle;
        private System.Windows.Forms.Label lblAvgBrightnessValue;
        private WinFormsApp2.Controls.SimpleProgressBar progressAvgBrightness;
        private WinFormsApp2.Controls.RoundedPanel pnlEnergy;
        private System.Windows.Forms.Label lblEnergyIcon;
        private System.Windows.Forms.Label lblEnergyTitle;
        private System.Windows.Forms.Label lblEnergyValue;
        private WinFormsApp2.Controls.SimpleProgressBar progressEnergy;
        private WinFormsApp2.Controls.RoundedPanel pnlRoomBrightness;
        private System.Windows.Forms.Label lblRoomBrightnessTitle;
        private System.Windows.Forms.Label lblRoomBrightnessSubtitle;
        private System.Windows.Forms.Label lblLivingRoomIcon;
        private System.Windows.Forms.Label lblLivingRoomName;
        private System.Windows.Forms.Label lblLivingRoomStatus;
        private WinFormsApp2.Controls.SimpleProgressBar progressLivingRoom;
        private System.Windows.Forms.Label lblLivingRoomValue;
        private System.Windows.Forms.Label lblBedroomIcon;
        private System.Windows.Forms.Label lblBedroomName;
        private System.Windows.Forms.Label lblBedroomStatus;
        private WinFormsApp2.Controls.SimpleProgressBar progressBedroom;
        private System.Windows.Forms.Label lblBedroomValue;
        private System.Windows.Forms.Label lblKitchenIcon;
        private System.Windows.Forms.Label lblKitchenName;
        private System.Windows.Forms.Label lblKitchenStatus;
        private WinFormsApp2.Controls.SimpleProgressBar progressKitchen;
        private System.Windows.Forms.Label lblKitchenValue;
        private System.Windows.Forms.Label lblBathroomIcon;
        private System.Windows.Forms.Label lblBathroomName;
        private System.Windows.Forms.Label lblBathroomStatus;
        private WinFormsApp2.Controls.SimpleProgressBar progressBathroom;
        private System.Windows.Forms.Label lblBathroomValue;
    }
}
```

### `UserControls/RoomsUserControl.cs`

```csharp
using System.Windows.Forms;
using WinFormsApp2.classes;

namespace WinFormsApp2.UserControls
{
    // The Rooms page: one row for every room.
    public partial class RoomsUserControl : UserControl
    {
        public RoomsUserControl()
        {
            InitializeComponent();
        }

        public void LoadData()
        {
            rowLivingRoom.Room = AppData.Rooms[0];
            rowBedroom.Room = AppData.Rooms[1];
            rowKitchen.Room = AppData.Rooms[2];
            rowBathroom.Room = AppData.Rooms[3];
            RefreshData();
        }

        public void RefreshData()
        {
            rowLivingRoom.RefreshFromRoom();
            rowBedroom.RefreshFromRoom();
            rowKitchen.RefreshFromRoom();
            rowBathroom.RefreshFromRoom();

            lblRoomsSummary.Text = AppData.Rooms.Count + " Rooms  •  " + AppData.GetOnRoomsCount() + " Lights On";
        }
    }
}
```

### `UserControls/RoomsUserControl.Designer.cs`

```csharp
namespace WinFormsApp2.UserControls
{
    partial class RoomsUserControl
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Component Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            this.pnlTitleIcon = new WinFormsApp2.Controls.RoundedPanel();
            this.lblTitleIcon = new System.Windows.Forms.Label();
            this.lblTitle = new System.Windows.Forms.Label();
            this.lblSubtitle = new System.Windows.Forms.Label();
            this.pnlRoomsSummary = new WinFormsApp2.Controls.RoundedPanel();
            this.lblSummaryIcon = new System.Windows.Forms.Label();
            this.lblRoomsSummary = new System.Windows.Forms.Label();
            this.rowLivingRoom = new WinFormsApp2.UserControls.RoomRowUserControl();
            this.rowBedroom = new WinFormsApp2.UserControls.RoomRowUserControl();
            this.rowKitchen = new WinFormsApp2.UserControls.RoomRowUserControl();
            this.rowBathroom = new WinFormsApp2.UserControls.RoomRowUserControl();
            this.pnlTitleIcon.SuspendLayout();
            this.pnlRoomsSummary.SuspendLayout();
            this.SuspendLayout();
            // 
            // pnlTitleIcon
            // 
            this.pnlTitleIcon.Controls.Add(this.lblTitleIcon);
            this.pnlTitleIcon.BackColor = System.Drawing.Color.Transparent;
            this.pnlTitleIcon.BorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(168)))), ((int)(((byte)(85)))), ((int)(((byte)(247)))));
            this.pnlTitleIcon.BorderRadius = 14;
            this.pnlTitleIcon.BorderThickness = 1F;
            this.pnlTitleIcon.FillColor = System.Drawing.Color.FromArgb(((int)(((byte)(27)))), ((int)(((byte)(21)))), ((int)(((byte)(56)))));
            this.pnlTitleIcon.Location = new System.Drawing.Point(24, 18);
            this.pnlTitleIcon.Padding = new System.Windows.Forms.Padding(0, 0, 0, 0);
            this.pnlTitleIcon.Size = new System.Drawing.Size(58, 58);
            this.pnlTitleIcon.Name = "pnlTitleIcon";
            this.pnlTitleIcon.TabIndex = 0;
            // 
            // lblTitleIcon
            // 
            this.lblTitleIcon.AutoSize = true;
            this.lblTitleIcon.BackColor = System.Drawing.Color.Transparent;
            this.lblTitleIcon.Font = new System.Drawing.Font("Segoe MDL2 Assets", 22F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblTitleIcon.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(192)))), ((int)(((byte)(132)))), ((int)(((byte)(252)))));
            this.lblTitleIcon.Location = new System.Drawing.Point(12, 13);
            this.lblTitleIcon.Size = new System.Drawing.Size(41, 45);
            this.lblTitleIcon.Text = "\uF0E2";
            this.lblTitleIcon.UseMnemonic = false;
            this.lblTitleIcon.Name = "lblTitleIcon";
            this.lblTitleIcon.TabIndex = 0;
            // 
            // lblTitle
            // 
            this.lblTitle.AutoSize = true;
            this.lblTitle.BackColor = System.Drawing.Color.Transparent;
            this.lblTitle.Font = new System.Drawing.Font("Segoe UI", 20F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.lblTitle.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.lblTitle.Location = new System.Drawing.Point(94, 14);
            this.lblTitle.Size = new System.Drawing.Size(84, 42);
            this.lblTitle.Text = "Rooms";
            this.lblTitle.UseMnemonic = false;
            this.lblTitle.Name = "lblTitle";
            this.lblTitle.TabIndex = 1;
            // 
            // lblSubtitle
            // 
            this.lblSubtitle.AutoSize = true;
            this.lblSubtitle.BackColor = System.Drawing.Color.Transparent;
            this.lblSubtitle.Font = new System.Drawing.Font("Segoe UI", 10F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblSubtitle.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(165)))), ((int)(((byte)(161)))), ((int)(((byte)(194)))));
            this.lblSubtitle.Location = new System.Drawing.Point(97, 54);
            this.lblSubtitle.Size = new System.Drawing.Size(223, 23);
            this.lblSubtitle.Text = "Manage the lights of every room";
            this.lblSubtitle.UseMnemonic = false;
            this.lblSubtitle.Name = "lblSubtitle";
            this.lblSubtitle.TabIndex = 2;
            // 
            // pnlRoomsSummary
            // 
            this.pnlRoomsSummary.Controls.Add(this.lblSummaryIcon);
            this.pnlRoomsSummary.Controls.Add(this.lblRoomsSummary);
            this.pnlRoomsSummary.BackColor = System.Drawing.Color.Transparent;
            this.pnlRoomsSummary.BorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(56)))), ((int)(((byte)(43)))), ((int)(((byte)(99)))));
            this.pnlRoomsSummary.BorderRadius = 14;
            this.pnlRoomsSummary.BorderThickness = 1F;
            this.pnlRoomsSummary.FillColor = System.Drawing.Color.FromArgb(((int)(((byte)(27)))), ((int)(((byte)(21)))), ((int)(((byte)(56)))));
            this.pnlRoomsSummary.Location = new System.Drawing.Point(896, 20);
            this.pnlRoomsSummary.Padding = new System.Windows.Forms.Padding(0, 0, 0, 0);
            this.pnlRoomsSummary.Size = new System.Drawing.Size(250, 56);
            this.pnlRoomsSummary.Name = "pnlRoomsSummary";
            this.pnlRoomsSummary.TabIndex = 3;
            // 
            // lblSummaryIcon
            // 
            this.lblSummaryIcon.AutoSize = true;
            this.lblSummaryIcon.BackColor = System.Drawing.Color.Transparent;
            this.lblSummaryIcon.Font = new System.Drawing.Font("Segoe MDL2 Assets", 16F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblSummaryIcon.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(192)))), ((int)(((byte)(132)))), ((int)(((byte)(252)))));
            this.lblSummaryIcon.Location = new System.Drawing.Point(14, 16);
            this.lblSummaryIcon.Size = new System.Drawing.Size(30, 34);
            this.lblSummaryIcon.Text = "\uE80F";
            this.lblSummaryIcon.UseMnemonic = false;
            this.lblSummaryIcon.Name = "lblSummaryIcon";
            this.lblSummaryIcon.TabIndex = 0;
            // 
            // lblRoomsSummary
            // 
            this.lblRoomsSummary.AutoSize = true;
            this.lblRoomsSummary.BackColor = System.Drawing.Color.Transparent;
            this.lblRoomsSummary.Font = new System.Drawing.Font("Segoe UI", 10F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.lblRoomsSummary.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.lblRoomsSummary.Location = new System.Drawing.Point(44, 17);
            this.lblRoomsSummary.Size = new System.Drawing.Size(185, 23);
            this.lblRoomsSummary.Text = "4 Rooms  \u2022  3 Lights On";
            this.lblRoomsSummary.UseMnemonic = false;
            this.lblRoomsSummary.Name = "lblRoomsSummary";
            this.lblRoomsSummary.TabIndex = 1;
            // 
            // rowLivingRoom
            // 
            this.rowLivingRoom.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(9)))), ((int)(((byte)(8)))), ((int)(((byte)(23)))));
            this.rowLivingRoom.Brightness = 75;
            this.rowLivingRoom.LightsOn = true;
            this.rowLivingRoom.Location = new System.Drawing.Point(24, 100);
            this.rowLivingRoom.RoomIcon = "\uE7F4";
            this.rowLivingRoom.RoomImage = global::WinFormsApp2.Properties.Resources.living_room;
            this.rowLivingRoom.RoomName = "Living Room";
            this.rowLivingRoom.RoomSubtitle = "Relax & Enjoy";
            this.rowLivingRoom.Size = new System.Drawing.Size(1122, 136);
            this.rowLivingRoom.Name = "rowLivingRoom";
            this.rowLivingRoom.TabIndex = 4;
            // 
            // rowBedroom
            // 
            this.rowBedroom.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(9)))), ((int)(((byte)(8)))), ((int)(((byte)(23)))));
            this.rowBedroom.Brightness = 60;
            this.rowBedroom.LightsOn = true;
            this.rowBedroom.Location = new System.Drawing.Point(24, 250);
            this.rowBedroom.RoomIcon = "\uE708";
            this.rowBedroom.RoomImage = global::WinFormsApp2.Properties.Resources.bedroom;
            this.rowBedroom.RoomName = "Bedroom";
            this.rowBedroom.RoomSubtitle = "Sleep in Comfort";
            this.rowBedroom.Size = new System.Drawing.Size(1122, 136);
            this.rowBedroom.Name = "rowBedroom";
            this.rowBedroom.TabIndex = 5;
            // 
            // rowKitchen
            // 
            this.rowKitchen.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(9)))), ((int)(((byte)(8)))), ((int)(((byte)(23)))));
            this.rowKitchen.Brightness = 80;
            this.rowKitchen.LightsOn = true;
            this.rowKitchen.Location = new System.Drawing.Point(24, 400);
            this.rowKitchen.RoomIcon = "\uED56";
            this.rowKitchen.RoomImage = global::WinFormsApp2.Properties.Resources.kitchen;
            this.rowKitchen.RoomName = "Kitchen";
            this.rowKitchen.RoomSubtitle = "Cook with Clarity";
            this.rowKitchen.Size = new System.Drawing.Size(1122, 136);
            this.rowKitchen.Name = "rowKitchen";
            this.rowKitchen.TabIndex = 6;
            // 
            // rowBathroom
            // 
            this.rowBathroom.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(9)))), ((int)(((byte)(8)))), ((int)(((byte)(23)))));
            this.rowBathroom.Brightness = 0;
            this.rowBathroom.LightsOn = false;
            this.rowBathroom.Location = new System.Drawing.Point(24, 550);
            this.rowBathroom.RoomIcon = "\uEB42";
            this.rowBathroom.RoomImage = global::WinFormsApp2.Properties.Resources.bathroom;
            this.rowBathroom.RoomName = "Bathroom";
            this.rowBathroom.RoomSubtitle = "Fresh & Bright";
            this.rowBathroom.Size = new System.Drawing.Size(1122, 136);
            this.rowBathroom.Name = "rowBathroom";
            this.rowBathroom.TabIndex = 7;
            // 
            // RoomsUserControl
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(9)))), ((int)(((byte)(8)))), ((int)(((byte)(23)))));
            this.Controls.Add(this.pnlTitleIcon);
            this.Controls.Add(this.lblTitle);
            this.Controls.Add(this.lblSubtitle);
            this.Controls.Add(this.pnlRoomsSummary);
            this.Controls.Add(this.rowLivingRoom);
            this.Controls.Add(this.rowBedroom);
            this.Controls.Add(this.rowKitchen);
            this.Controls.Add(this.rowBathroom);
            this.Size = new System.Drawing.Size(1170, 750);
            this.Name = "RoomsUserControl";
            this.pnlTitleIcon.ResumeLayout(false);
            this.pnlTitleIcon.PerformLayout();
            this.pnlRoomsSummary.ResumeLayout(false);
            this.pnlRoomsSummary.PerformLayout();
            this.ResumeLayout(false);
            this.PerformLayout();

        }

        #endregion

        private WinFormsApp2.Controls.RoundedPanel pnlTitleIcon;
        private System.Windows.Forms.Label lblTitleIcon;
        private System.Windows.Forms.Label lblTitle;
        private System.Windows.Forms.Label lblSubtitle;
        private WinFormsApp2.Controls.RoundedPanel pnlRoomsSummary;
        private System.Windows.Forms.Label lblSummaryIcon;
        private System.Windows.Forms.Label lblRoomsSummary;
        private WinFormsApp2.UserControls.RoomRowUserControl rowLivingRoom;
        private WinFormsApp2.UserControls.RoomRowUserControl rowBedroom;
        private WinFormsApp2.UserControls.RoomRowUserControl rowKitchen;
        private WinFormsApp2.UserControls.RoomRowUserControl rowBathroom;
    }
}
```

### `UserControls/RoomRowUserControl.cs`

```csharp
using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using WinFormsApp2.classes;
using WinFormsApp2.Forms;

namespace WinFormsApp2.UserControls
{
    // One wide room row on the Rooms page.
    // Works the same way as LightingCardUserControl, only the layout is different.
    public partial class RoomRowUserControl : UserControl
    {
        private string roomName = "Living Room";
        private string roomSubtitle = "Relax & Enjoy";
        private string roomIcon = "\uE7F4";
        private bool lightsOn = true;
        private int brightness = 75;
        private Color lightColor = AppColors.AccentPurple;

        public RoomRowUserControl()
        {
            InitializeComponent();
        }

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public RoomData Room { get; set; }

        [Category("SmartHome")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string RoomName
        {
            get { return roomName; }
            set { roomName = value; UpdateView(); }
        }

        [Category("SmartHome")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string RoomSubtitle
        {
            get { return roomSubtitle; }
            set { roomSubtitle = value; UpdateView(); }
        }

        [Category("SmartHome")]
        [Description("Icon character from the 'Segoe MDL2 Assets' font")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string RoomIcon
        {
            get { return roomIcon; }
            set { roomIcon = value; UpdateView(); }
        }

        [Category("SmartHome")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Image RoomImage
        {
            get { return picRoom.Image; }
            set { picRoom.Image = value; }
        }

        [Category("SmartHome")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool LightsOn
        {
            get { return lightsOn; }
            set { lightsOn = value; UpdateView(); }
        }

        [Category("SmartHome")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int Brightness
        {
            get { return brightness; }
            set { brightness = Math.Max(0, Math.Min(100, value)); UpdateView(); }
        }

        public void RefreshFromRoom()
        {
            if (Room == null) return;

            roomName = Room.Name;
            roomSubtitle = Room.Subtitle;
            lightsOn = Room.IsOn;
            brightness = Room.Brightness;
            lightColor = Room.LightColor;
            UpdateView();
        }

        private void UpdateView()
        {
            lblRoomName.Text = roomName;
            lblRoomSubtitle.Text = roomSubtitle;
            lblRoomIcon.Text = roomIcon;

            trackBrightness.Value = brightness;
            lblBrightnessValue.Text = brightness + "%";

            if (lightsOn)
            {
                lblLightStatus.Text = "Lights On";
                lblLightStatus.ForeColor = lightColor;
                lblBulbIcon.ForeColor = lightColor;
                btnToggle.Text = "Turn Off";
                btnToggle.BackColor = AppColors.PrimaryPurple;
                btnToggle.FlatAppearance.BorderColor = AppColors.PrimaryPurple;
            }
            else
            {
                lblLightStatus.Text = "Lights Off";
                lblLightStatus.ForeColor = AppColors.SecondaryText;
                lblBulbIcon.ForeColor = AppColors.SecondaryText;
                btnToggle.Text = "Turn On";
                btnToggle.BackColor = AppColors.SecondaryBackground;
                btnToggle.FlatAppearance.BorderColor = AppColors.Border;
            }
        }

        private void trackBrightness_Scroll(object sender, EventArgs e)
        {
            if (Room != null)
            {
                Room.SetBrightness(trackBrightness.Value);
                AppData.NotifyDataChanged();
            }
            else
            {
                brightness = trackBrightness.Value;
                lightsOn = brightness > 0;
                UpdateView();
            }
        }

        private void btnToggle_Click(object sender, EventArgs e)
        {
            if (Room == null) return;

            if (Room.IsOn)
            {
                Room.TurnOff();
            }
            else
            {
                Room.TurnOn();
            }
            AppData.NotifyDataChanged();
        }

        private void btnSettings_Click(object sender, EventArgs e)
        {
            if (Room == null) return;

            using (RoomSettingsForm settingsForm = new RoomSettingsForm())
            {
                settingsForm.LoadRoom(Room);
                if (settingsForm.ShowDialog(FindForm()) == DialogResult.OK)
                {
                    AppData.NotifyDataChanged();
                }
            }
        }
    }
}
```

### `UserControls/RoomRowUserControl.Designer.cs`

```csharp
namespace WinFormsApp2.UserControls
{
    partial class RoomRowUserControl
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Component Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            this.pnlRow = new WinFormsApp2.Controls.RoundedPanel();
            this.picRoom = new System.Windows.Forms.PictureBox();
            this.lblRoomIcon = new System.Windows.Forms.Label();
            this.lblRoomName = new System.Windows.Forms.Label();
            this.lblRoomSubtitle = new System.Windows.Forms.Label();
            this.lblOnline = new System.Windows.Forms.Label();
            this.lblLightStatusTitle = new System.Windows.Forms.Label();
            this.lblBulbIcon = new System.Windows.Forms.Label();
            this.lblLightStatus = new System.Windows.Forms.Label();
            this.lblBrightnessTitle = new System.Windows.Forms.Label();
            this.lblBrightnessValue = new System.Windows.Forms.Label();
            this.trackBrightness = new System.Windows.Forms.TrackBar();
            this.btnToggle = new System.Windows.Forms.Button();
            this.btnSettings = new System.Windows.Forms.Button();
            this.pnlRow.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.picRoom)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.trackBrightness)).BeginInit();
            this.SuspendLayout();
            // 
            // pnlRow
            // 
            this.pnlRow.Controls.Add(this.picRoom);
            this.pnlRow.Controls.Add(this.lblRoomIcon);
            this.pnlRow.Controls.Add(this.lblRoomName);
            this.pnlRow.Controls.Add(this.lblRoomSubtitle);
            this.pnlRow.Controls.Add(this.lblOnline);
            this.pnlRow.Controls.Add(this.lblLightStatusTitle);
            this.pnlRow.Controls.Add(this.lblBulbIcon);
            this.pnlRow.Controls.Add(this.lblLightStatus);
            this.pnlRow.Controls.Add(this.lblBrightnessTitle);
            this.pnlRow.Controls.Add(this.lblBrightnessValue);
            this.pnlRow.Controls.Add(this.trackBrightness);
            this.pnlRow.Controls.Add(this.btnToggle);
            this.pnlRow.Controls.Add(this.btnSettings);
            this.pnlRow.BackColor = System.Drawing.Color.Transparent;
            this.pnlRow.BorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(56)))), ((int)(((byte)(43)))), ((int)(((byte)(99)))));
            this.pnlRow.BorderRadius = 16;
            this.pnlRow.BorderThickness = 1F;
            this.pnlRow.FillColor = System.Drawing.Color.FromArgb(((int)(((byte)(27)))), ((int)(((byte)(21)))), ((int)(((byte)(56)))));
            this.pnlRow.Dock = System.Windows.Forms.DockStyle.Fill;
            this.pnlRow.Location = new System.Drawing.Point(0, 0);
            this.pnlRow.Padding = new System.Windows.Forms.Padding(0, 0, 0, 0);
            this.pnlRow.Size = new System.Drawing.Size(1122, 136);
            this.pnlRow.Name = "pnlRow";
            this.pnlRow.TabIndex = 0;
            // 
            // picRoom
            // 
            this.picRoom.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(21)))), ((int)(((byte)(17)))), ((int)(((byte)(46)))));
            this.picRoom.Image = global::WinFormsApp2.Properties.Resources.living_room;
            this.picRoom.Location = new System.Drawing.Point(12, 12);
            this.picRoom.Size = new System.Drawing.Size(200, 112);
            this.picRoom.SizeMode = System.Windows.Forms.PictureBoxSizeMode.StretchImage;
            this.picRoom.TabStop = false;
            this.picRoom.Name = "picRoom";
            this.picRoom.TabIndex = 0;
            // 
            // lblRoomIcon
            // 
            this.lblRoomIcon.AutoSize = true;
            this.lblRoomIcon.BackColor = System.Drawing.Color.Transparent;
            this.lblRoomIcon.Font = new System.Drawing.Font("Segoe MDL2 Assets", 15F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblRoomIcon.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(192)))), ((int)(((byte)(132)))), ((int)(((byte)(252)))));
            this.lblRoomIcon.Location = new System.Drawing.Point(232, 20);
            this.lblRoomIcon.Size = new System.Drawing.Size(28, 32);
            this.lblRoomIcon.Text = "\uE7F4";
            this.lblRoomIcon.UseMnemonic = false;
            this.lblRoomIcon.Name = "lblRoomIcon";
            this.lblRoomIcon.TabIndex = 1;
            // 
            // lblRoomName
            // 
            this.lblRoomName.AutoSize = true;
            this.lblRoomName.BackColor = System.Drawing.Color.Transparent;
            this.lblRoomName.Font = new System.Drawing.Font("Segoe UI", 14F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.lblRoomName.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.lblRoomName.Location = new System.Drawing.Point(262, 14);
            this.lblRoomName.Size = new System.Drawing.Size(126, 30);
            this.lblRoomName.Text = "Living Room";
            this.lblRoomName.UseMnemonic = false;
            this.lblRoomName.Name = "lblRoomName";
            this.lblRoomName.TabIndex = 2;
            // 
            // lblRoomSubtitle
            // 
            this.lblRoomSubtitle.AutoSize = true;
            this.lblRoomSubtitle.BackColor = System.Drawing.Color.Transparent;
            this.lblRoomSubtitle.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblRoomSubtitle.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(165)))), ((int)(((byte)(161)))), ((int)(((byte)(194)))));
            this.lblRoomSubtitle.Location = new System.Drawing.Point(264, 44);
            this.lblRoomSubtitle.Size = new System.Drawing.Size(87, 21);
            this.lblRoomSubtitle.Text = "Relax & Enjoy";
            this.lblRoomSubtitle.UseMnemonic = false;
            this.lblRoomSubtitle.Name = "lblRoomSubtitle";
            this.lblRoomSubtitle.TabIndex = 3;
            // 
            // lblOnline
            // 
            this.lblOnline.AutoSize = true;
            this.lblOnline.BackColor = System.Drawing.Color.Transparent;
            this.lblOnline.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.lblOnline.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(34)))), ((int)(((byte)(230)))), ((int)(((byte)(168)))));
            this.lblOnline.Location = new System.Drawing.Point(264, 82);
            this.lblOnline.Size = new System.Drawing.Size(62, 21);
            this.lblOnline.Text = "\u25CF Online";
            this.lblOnline.UseMnemonic = false;
            this.lblOnline.Name = "lblOnline";
            this.lblOnline.TabIndex = 4;
            // 
            // lblLightStatusTitle
            // 
            this.lblLightStatusTitle.AutoSize = true;
            this.lblLightStatusTitle.BackColor = System.Drawing.Color.Transparent;
            this.lblLightStatusTitle.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblLightStatusTitle.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(165)))), ((int)(((byte)(161)))), ((int)(((byte)(194)))));
            this.lblLightStatusTitle.Location = new System.Drawing.Point(470, 30);
            this.lblLightStatusTitle.Size = new System.Drawing.Size(81, 21);
            this.lblLightStatusTitle.Text = "Light Status";
            this.lblLightStatusTitle.UseMnemonic = false;
            this.lblLightStatusTitle.Name = "lblLightStatusTitle";
            this.lblLightStatusTitle.TabIndex = 5;
            // 
            // lblBulbIcon
            // 
            this.lblBulbIcon.AutoSize = true;
            this.lblBulbIcon.BackColor = System.Drawing.Color.Transparent;
            this.lblBulbIcon.Font = new System.Drawing.Font("Segoe MDL2 Assets", 12F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblBulbIcon.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(168)))), ((int)(((byte)(85)))), ((int)(((byte)(247)))));
            this.lblBulbIcon.Location = new System.Drawing.Point(470, 58);
            this.lblBulbIcon.Size = new System.Drawing.Size(22, 26);
            this.lblBulbIcon.Text = "\uEA80";
            this.lblBulbIcon.UseMnemonic = false;
            this.lblBulbIcon.Name = "lblBulbIcon";
            this.lblBulbIcon.TabIndex = 6;
            // 
            // lblLightStatus
            // 
            this.lblLightStatus.AutoSize = true;
            this.lblLightStatus.BackColor = System.Drawing.Color.Transparent;
            this.lblLightStatus.Font = new System.Drawing.Font("Segoe UI", 12F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.lblLightStatus.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(168)))), ((int)(((byte)(85)))), ((int)(((byte)(247)))));
            this.lblLightStatus.Location = new System.Drawing.Point(494, 54);
            this.lblLightStatus.Size = new System.Drawing.Size(90, 26);
            this.lblLightStatus.Text = "Lights On";
            this.lblLightStatus.UseMnemonic = false;
            this.lblLightStatus.Name = "lblLightStatus";
            this.lblLightStatus.TabIndex = 7;
            // 
            // lblBrightnessTitle
            // 
            this.lblBrightnessTitle.AutoSize = true;
            this.lblBrightnessTitle.BackColor = System.Drawing.Color.Transparent;
            this.lblBrightnessTitle.Font = new System.Drawing.Font("Segoe UI", 9F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblBrightnessTitle.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(165)))), ((int)(((byte)(161)))), ((int)(((byte)(194)))));
            this.lblBrightnessTitle.Location = new System.Drawing.Point(640, 30);
            this.lblBrightnessTitle.Size = new System.Drawing.Size(68, 21);
            this.lblBrightnessTitle.Text = "Brightness";
            this.lblBrightnessTitle.UseMnemonic = false;
            this.lblBrightnessTitle.Name = "lblBrightnessTitle";
            this.lblBrightnessTitle.TabIndex = 8;
            // 
            // lblBrightnessValue
            // 
            this.lblBrightnessValue.AutoSize = false;
            this.lblBrightnessValue.BackColor = System.Drawing.Color.Transparent;
            this.lblBrightnessValue.Font = new System.Drawing.Font("Segoe UI", 11F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.lblBrightnessValue.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.lblBrightnessValue.Location = new System.Drawing.Point(830, 26);
            this.lblBrightnessValue.Size = new System.Drawing.Size(60, 24);
            this.lblBrightnessValue.Text = "75%";
            this.lblBrightnessValue.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
            this.lblBrightnessValue.UseMnemonic = false;
            this.lblBrightnessValue.Name = "lblBrightnessValue";
            this.lblBrightnessValue.TabIndex = 9;
            // 
            // trackBrightness
            // 
            this.trackBrightness.AutoSize = false;
            this.trackBrightness.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(27)))), ((int)(((byte)(21)))), ((int)(((byte)(56)))));
            this.trackBrightness.Cursor = System.Windows.Forms.Cursors.Hand;
            this.trackBrightness.Location = new System.Drawing.Point(632, 62);
            this.trackBrightness.Maximum = 100;
            this.trackBrightness.Size = new System.Drawing.Size(262, 30);
            this.trackBrightness.TickFrequency = 10;
            this.trackBrightness.TickStyle = System.Windows.Forms.TickStyle.None;
            this.trackBrightness.Value = 75;
            this.trackBrightness.Name = "trackBrightness";
            this.trackBrightness.TabIndex = 10;
            this.trackBrightness.Scroll += new System.EventHandler(this.trackBrightness_Scroll);
            // 
            // btnToggle
            // 
            this.btnToggle.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(124)))), ((int)(((byte)(58)))), ((int)(((byte)(237)))));
            this.btnToggle.Cursor = System.Windows.Forms.Cursors.Hand;
            this.btnToggle.FlatAppearance.BorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(124)))), ((int)(((byte)(58)))), ((int)(((byte)(237)))));
            this.btnToggle.FlatAppearance.BorderSize = 0;
            this.btnToggle.FlatAppearance.MouseDownBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(109)))), ((int)(((byte)(40)))), ((int)(((byte)(217)))));
            this.btnToggle.FlatAppearance.MouseOverBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(139)))), ((int)(((byte)(92)))), ((int)(((byte)(246)))));
            this.btnToggle.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnToggle.Font = new System.Drawing.Font("Segoe UI", 9.75F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.btnToggle.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.btnToggle.Image = global::WinFormsApp2.Properties.Resources.btn_power;
            this.btnToggle.ImageAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this.btnToggle.Location = new System.Drawing.Point(924, 24);
            this.btnToggle.Size = new System.Drawing.Size(180, 40);
            this.btnToggle.Text = "Turn Off";
            this.btnToggle.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this.btnToggle.TextImageRelation = System.Windows.Forms.TextImageRelation.ImageBeforeText;
            this.btnToggle.UseVisualStyleBackColor = false;
            this.btnToggle.Name = "btnToggle";
            this.btnToggle.TabIndex = 11;
            this.btnToggle.Click += new System.EventHandler(this.btnToggle_Click);
            // 
            // btnSettings
            // 
            this.btnSettings.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(21)))), ((int)(((byte)(17)))), ((int)(((byte)(46)))));
            this.btnSettings.Cursor = System.Windows.Forms.Cursors.Hand;
            this.btnSettings.FlatAppearance.BorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(56)))), ((int)(((byte)(43)))), ((int)(((byte)(99)))));
            this.btnSettings.FlatAppearance.BorderSize = 1;
            this.btnSettings.FlatAppearance.MouseDownBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(42)))), ((int)(((byte)(33)))), ((int)(((byte)(86)))));
            this.btnSettings.FlatAppearance.MouseOverBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(34)))), ((int)(((byte)(27)))), ((int)(((byte)(69)))));
            this.btnSettings.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnSettings.Font = new System.Drawing.Font("Segoe UI", 9.75F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.btnSettings.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(216)))), ((int)(((byte)(204)))), ((int)(((byte)(255)))));
            this.btnSettings.Image = global::WinFormsApp2.Properties.Resources.btn_settings;
            this.btnSettings.ImageAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this.btnSettings.Location = new System.Drawing.Point(924, 72);
            this.btnSettings.Size = new System.Drawing.Size(180, 40);
            this.btnSettings.Text = "Settings";
            this.btnSettings.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this.btnSettings.TextImageRelation = System.Windows.Forms.TextImageRelation.ImageBeforeText;
            this.btnSettings.UseVisualStyleBackColor = false;
            this.btnSettings.Name = "btnSettings";
            this.btnSettings.TabIndex = 12;
            this.btnSettings.Click += new System.EventHandler(this.btnSettings_Click);
            // 
            // RoomRowUserControl
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(9)))), ((int)(((byte)(8)))), ((int)(((byte)(23)))));
            this.Controls.Add(this.pnlRow);
            this.Size = new System.Drawing.Size(1122, 136);
            this.Name = "RoomRowUserControl";
            ((System.ComponentModel.ISupportInitialize)(this.picRoom)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.trackBrightness)).EndInit();
            this.pnlRow.ResumeLayout(false);
            this.pnlRow.PerformLayout();
            this.ResumeLayout(false);

        }

        #endregion

        private WinFormsApp2.Controls.RoundedPanel pnlRow;
        private System.Windows.Forms.PictureBox picRoom;
        private System.Windows.Forms.Label lblRoomIcon;
        private System.Windows.Forms.Label lblRoomName;
        private System.Windows.Forms.Label lblRoomSubtitle;
        private System.Windows.Forms.Label lblOnline;
        private System.Windows.Forms.Label lblLightStatusTitle;
        private System.Windows.Forms.Label lblBulbIcon;
        private System.Windows.Forms.Label lblLightStatus;
        private System.Windows.Forms.Label lblBrightnessTitle;
        private System.Windows.Forms.Label lblBrightnessValue;
        private System.Windows.Forms.TrackBar trackBrightness;
        private System.Windows.Forms.Button btnToggle;
        private System.Windows.Forms.Button btnSettings;
    }
}
```

### `UserControls/SettingsUserControl.cs`

```csharp
using System;
using System.Windows.Forms;
using WinFormsApp2.classes;

namespace WinFormsApp2.UserControls
{
    // The Settings page. Settings are saved to settings.json.
    public partial class SettingsUserControl : UserControl
    {
        public SettingsUserControl()
        {
            InitializeComponent();
        }

        // Shows the current settings in the controls
        public void LoadData()
        {
            AppSettings settings = AppData.Settings;

            trackDefaultBrightness.Value = settings.DefaultBrightness;
            lblDefaultBrightnessValue.Text = settings.DefaultBrightness + "%";
            chkNotifications.Checked = settings.NotificationsEnabled;
            chkAutoOff.Checked = settings.AutoOffEnabled;

            cmbTheme.SelectedIndex = cmbTheme.Items.IndexOf(settings.Theme);
            if (cmbTheme.SelectedIndex < 0)
            {
                cmbTheme.SelectedIndex = 0;
            }
        }

        private void trackDefaultBrightness_Scroll(object sender, EventArgs e)
        {
            lblDefaultBrightnessValue.Text = trackDefaultBrightness.Value + "%";
        }

        private void btnSaveSettings_Click(object sender, EventArgs e)
        {
            AppData.Settings.DefaultBrightness = trackDefaultBrightness.Value;
            AppData.Settings.NotificationsEnabled = chkNotifications.Checked;
            AppData.Settings.AutoOffEnabled = chkAutoOff.Checked;
            AppData.Settings.Theme = cmbTheme.Text;
            AppData.SaveSettings();

            lblSaveStatus.Text = "Settings saved successfully.";
        }

        private void btnResetSettings_Click(object sender, EventArgs e)
        {
            AppData.Settings = new AppSettings();
            AppData.SaveSettings();
            LoadData();

            lblSaveStatus.Text = "Settings reset to default values.";
        }
    }
}
```

### `UserControls/SettingsUserControl.Designer.cs`

```csharp
namespace WinFormsApp2.UserControls
{
    partial class SettingsUserControl
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Component Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            this.pnlTitleIcon = new WinFormsApp2.Controls.RoundedPanel();
            this.lblTitleIcon = new System.Windows.Forms.Label();
            this.lblTitle = new System.Windows.Forms.Label();
            this.lblSubtitle = new System.Windows.Forms.Label();
            this.pnlLightingSettings = new WinFormsApp2.Controls.RoundedPanel();
            this.lblLightingSettingsIcon = new System.Windows.Forms.Label();
            this.lblLightingSettingsTitle = new System.Windows.Forms.Label();
            this.lblDefaultBrightness = new System.Windows.Forms.Label();
            this.lblDefaultBrightnessValue = new System.Windows.Forms.Label();
            this.trackDefaultBrightness = new System.Windows.Forms.TrackBar();
            this.lblDefaultBrightnessHint = new System.Windows.Forms.Label();
            this.chkAutoOff = new System.Windows.Forms.CheckBox();
            this.lblAutoOffHint = new System.Windows.Forms.Label();
            this.pnlGeneralSettings = new WinFormsApp2.Controls.RoundedPanel();
            this.lblGeneralSettingsIcon = new System.Windows.Forms.Label();
            this.lblGeneralSettingsTitle = new System.Windows.Forms.Label();
            this.chkNotifications = new System.Windows.Forms.CheckBox();
            this.lblNotificationsHint = new System.Windows.Forms.Label();
            this.lblTheme = new System.Windows.Forms.Label();
            this.cmbTheme = new System.Windows.Forms.ComboBox();
            this.btnSaveSettings = new System.Windows.Forms.Button();
            this.btnResetSettings = new System.Windows.Forms.Button();
            this.lblSaveStatus = new System.Windows.Forms.Label();
            this.pnlTitleIcon.SuspendLayout();
            this.pnlLightingSettings.SuspendLayout();
            this.pnlGeneralSettings.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.trackDefaultBrightness)).BeginInit();
            this.SuspendLayout();
            // 
            // pnlTitleIcon
            // 
            this.pnlTitleIcon.Controls.Add(this.lblTitleIcon);
            this.pnlTitleIcon.BackColor = System.Drawing.Color.Transparent;
            this.pnlTitleIcon.BorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(168)))), ((int)(((byte)(85)))), ((int)(((byte)(247)))));
            this.pnlTitleIcon.BorderRadius = 14;
            this.pnlTitleIcon.BorderThickness = 1F;
            this.pnlTitleIcon.FillColor = System.Drawing.Color.FromArgb(((int)(((byte)(27)))), ((int)(((byte)(21)))), ((int)(((byte)(56)))));
            this.pnlTitleIcon.Location = new System.Drawing.Point(24, 18);
            this.pnlTitleIcon.Padding = new System.Windows.Forms.Padding(0, 0, 0, 0);
            this.pnlTitleIcon.Size = new System.Drawing.Size(58, 58);
            this.pnlTitleIcon.Name = "pnlTitleIcon";
            this.pnlTitleIcon.TabIndex = 0;
            // 
            // lblTitleIcon
            // 
            this.lblTitleIcon.AutoSize = true;
            this.lblTitleIcon.BackColor = System.Drawing.Color.Transparent;
            this.lblTitleIcon.Font = new System.Drawing.Font("Segoe MDL2 Assets", 22F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblTitleIcon.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(192)))), ((int)(((byte)(132)))), ((int)(((byte)(252)))));
            this.lblTitleIcon.Location = new System.Drawing.Point(12, 13);
            this.lblTitleIcon.Size = new System.Drawing.Size(41, 45);
            this.lblTitleIcon.Text = "\uE713";
            this.lblTitleIcon.UseMnemonic = false;
            this.lblTitleIcon.Name = "lblTitleIcon";
            this.lblTitleIcon.TabIndex = 0;
            // 
            // lblTitle
            // 
            this.lblTitle.AutoSize = true;
            this.lblTitle.BackColor = System.Drawing.Color.Transparent;
            this.lblTitle.Font = new System.Drawing.Font("Segoe UI", 20F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.lblTitle.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.lblTitle.Location = new System.Drawing.Point(94, 14);
            this.lblTitle.Size = new System.Drawing.Size(130, 42);
            this.lblTitle.Text = "Settings";
            this.lblTitle.UseMnemonic = false;
            this.lblTitle.Name = "lblTitle";
            this.lblTitle.TabIndex = 1;
            // 
            // lblSubtitle
            // 
            this.lblSubtitle.AutoSize = true;
            this.lblSubtitle.BackColor = System.Drawing.Color.Transparent;
            this.lblSubtitle.Font = new System.Drawing.Font("Segoe UI", 10F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblSubtitle.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(165)))), ((int)(((byte)(161)))), ((int)(((byte)(194)))));
            this.lblSubtitle.Location = new System.Drawing.Point(97, 54);
            this.lblSubtitle.Size = new System.Drawing.Size(250, 23);
            this.lblSubtitle.Text = "Customize your SmartHome experience";
            this.lblSubtitle.UseMnemonic = false;
            this.lblSubtitle.Name = "lblSubtitle";
            this.lblSubtitle.TabIndex = 2;
            // 
            // pnlLightingSettings
            // 
            this.pnlLightingSettings.Controls.Add(this.lblLightingSettingsIcon);
            this.pnlLightingSettings.Controls.Add(this.lblLightingSettingsTitle);
            this.pnlLightingSettings.Controls.Add(this.lblDefaultBrightness);
            this.pnlLightingSettings.Controls.Add(this.lblDefaultBrightnessValue);
            this.pnlLightingSettings.Controls.Add(this.trackDefaultBrightness);
            this.pnlLightingSettings.Controls.Add(this.lblDefaultBrightnessHint);
            this.pnlLightingSettings.Controls.Add(this.chkAutoOff);
            this.pnlLightingSettings.Controls.Add(this.lblAutoOffHint);
            this.pnlLightingSettings.BackColor = System.Drawing.Color.Transparent;
            this.pnlLightingSettings.BorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(56)))), ((int)(((byte)(43)))), ((int)(((byte)(99)))));
            this.pnlLightingSettings.BorderRadius = 16;
            this.pnlLightingSettings.BorderThickness = 1F;
            this.pnlLightingSettings.FillColor = System.Drawing.Color.FromArgb(((int)(((byte)(27)))), ((int)(((byte)(21)))), ((int)(((byte)(56)))));
            this.pnlLightingSettings.Location = new System.Drawing.Point(24, 100);
            this.pnlLightingSettings.Padding = new System.Windows.Forms.Padding(0, 0, 0, 0);
            this.pnlLightingSettings.Size = new System.Drawing.Size(548, 260);
            this.pnlLightingSettings.Name = "pnlLightingSettings";
            this.pnlLightingSettings.TabIndex = 3;
            // 
            // lblLightingSettingsIcon
            // 
            this.lblLightingSettingsIcon.AutoSize = true;
            this.lblLightingSettingsIcon.BackColor = System.Drawing.Color.Transparent;
            this.lblLightingSettingsIcon.Font = new System.Drawing.Font("Segoe MDL2 Assets", 15F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblLightingSettingsIcon.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(192)))), ((int)(((byte)(132)))), ((int)(((byte)(252)))));
            this.lblLightingSettingsIcon.Location = new System.Drawing.Point(20, 20);
            this.lblLightingSettingsIcon.Size = new System.Drawing.Size(28, 32);
            this.lblLightingSettingsIcon.Text = "\uEA80";
            this.lblLightingSettingsIcon.UseMnemonic = false;
            this.lblLightingSettingsIcon.Name = "lblLightingSettingsIcon";
            this.lblLightingSettingsIcon.TabIndex = 0;
            // 
            // lblLightingSettingsTitle
            // 
            this.lblLightingSettingsTitle.AutoSize = true;
            this.lblLightingSettingsTitle.BackColor = System.Drawing.Color.Transparent;
            this.lblLightingSettingsTitle.Font = new System.Drawing.Font("Segoe UI", 12F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.lblLightingSettingsTitle.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.lblLightingSettingsTitle.Location = new System.Drawing.Point(48, 14);
            this.lblLightingSettingsTitle.Size = new System.Drawing.Size(193, 26);
            this.lblLightingSettingsTitle.Text = "Lighting Preferences";
            this.lblLightingSettingsTitle.UseMnemonic = false;
            this.lblLightingSettingsTitle.Name = "lblLightingSettingsTitle";
            this.lblLightingSettingsTitle.TabIndex = 1;
            // 
            // lblDefaultBrightness
            // 
            this.lblDefaultBrightness.AutoSize = true;
            this.lblDefaultBrightness.BackColor = System.Drawing.Color.Transparent;
            this.lblDefaultBrightness.Font = new System.Drawing.Font("Segoe UI", 10F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblDefaultBrightness.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.lblDefaultBrightness.Location = new System.Drawing.Point(20, 66);
            this.lblDefaultBrightness.Size = new System.Drawing.Size(131, 23);
            this.lblDefaultBrightness.Text = "Default Brightness";
            this.lblDefaultBrightness.UseMnemonic = false;
            this.lblDefaultBrightness.Name = "lblDefaultBrightness";
            this.lblDefaultBrightness.TabIndex = 2;
            // 
            // lblDefaultBrightnessValue
            // 
            this.lblDefaultBrightnessValue.AutoSize = false;
            this.lblDefaultBrightnessValue.BackColor = System.Drawing.Color.Transparent;
            this.lblDefaultBrightnessValue.Font = new System.Drawing.Font("Segoe UI", 10.5F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.lblDefaultBrightnessValue.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.lblDefaultBrightnessValue.Location = new System.Drawing.Point(450, 64);
            this.lblDefaultBrightnessValue.Size = new System.Drawing.Size(78, 24);
            this.lblDefaultBrightnessValue.Text = "75%";
            this.lblDefaultBrightnessValue.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
            this.lblDefaultBrightnessValue.UseMnemonic = false;
            this.lblDefaultBrightnessValue.Name = "lblDefaultBrightnessValue";
            this.lblDefaultBrightnessValue.TabIndex = 3;
            // 
            // trackDefaultBrightness
            // 
            this.trackDefaultBrightness.AutoSize = false;
            this.trackDefaultBrightness.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(27)))), ((int)(((byte)(21)))), ((int)(((byte)(56)))));
            this.trackDefaultBrightness.Cursor = System.Windows.Forms.Cursors.Hand;
            this.trackDefaultBrightness.Location = new System.Drawing.Point(14, 96);
            this.trackDefaultBrightness.Maximum = 100;
            this.trackDefaultBrightness.Size = new System.Drawing.Size(520, 30);
            this.trackDefaultBrightness.TickFrequency = 10;
            this.trackDefaultBrightness.TickStyle = System.Windows.Forms.TickStyle.None;
            this.trackDefaultBrightness.Value = 75;
            this.trackDefaultBrightness.Name = "trackDefaultBrightness";
            this.trackDefaultBrightness.TabIndex = 4;
            this.trackDefaultBrightness.Scroll += new System.EventHandler(this.trackDefaultBrightness_Scroll);
            // 
            // lblDefaultBrightnessHint
            // 
            this.lblDefaultBrightnessHint.AutoSize = true;
            this.lblDefaultBrightnessHint.BackColor = System.Drawing.Color.Transparent;
            this.lblDefaultBrightnessHint.Font = new System.Drawing.Font("Segoe UI", 8.5F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblDefaultBrightnessHint.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(165)))), ((int)(((byte)(161)))), ((int)(((byte)(194)))));
            this.lblDefaultBrightnessHint.Location = new System.Drawing.Point(20, 132);
            this.lblDefaultBrightnessHint.Size = new System.Drawing.Size(232, 20);
            this.lblDefaultBrightnessHint.Text = "Used when a light is turned on from 0%";
            this.lblDefaultBrightnessHint.UseMnemonic = false;
            this.lblDefaultBrightnessHint.Name = "lblDefaultBrightnessHint";
            this.lblDefaultBrightnessHint.TabIndex = 5;
            // 
            // chkAutoOff
            // 
            this.chkAutoOff.AutoSize = true;
            this.chkAutoOff.BackColor = System.Drawing.Color.Transparent;
            this.chkAutoOff.Checked = false;
            this.chkAutoOff.Cursor = System.Windows.Forms.Cursors.Hand;
            this.chkAutoOff.Font = new System.Drawing.Font("Segoe UI", 10F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.chkAutoOff.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.chkAutoOff.Location = new System.Drawing.Point(20, 178);
            this.chkAutoOff.Size = new System.Drawing.Size(274, 23);
            this.chkAutoOff.Text = "Auto-Off lights when nobody is home";
            this.chkAutoOff.UseVisualStyleBackColor = true;
            this.chkAutoOff.Name = "chkAutoOff";
            this.chkAutoOff.TabIndex = 6;
            // 
            // lblAutoOffHint
            // 
            this.lblAutoOffHint.AutoSize = true;
            this.lblAutoOffHint.BackColor = System.Drawing.Color.Transparent;
            this.lblAutoOffHint.Font = new System.Drawing.Font("Segoe UI", 8.5F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblAutoOffHint.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(165)))), ((int)(((byte)(161)))), ((int)(((byte)(194)))));
            this.lblAutoOffHint.Location = new System.Drawing.Point(42, 206);
            this.lblAutoOffHint.Size = new System.Drawing.Size(309, 20);
            this.lblAutoOffHint.Text = "Simulated feature: lights turn off after 30 minutes";
            this.lblAutoOffHint.UseMnemonic = false;
            this.lblAutoOffHint.Name = "lblAutoOffHint";
            this.lblAutoOffHint.TabIndex = 7;
            // 
            // pnlGeneralSettings
            // 
            this.pnlGeneralSettings.Controls.Add(this.lblGeneralSettingsIcon);
            this.pnlGeneralSettings.Controls.Add(this.lblGeneralSettingsTitle);
            this.pnlGeneralSettings.Controls.Add(this.chkNotifications);
            this.pnlGeneralSettings.Controls.Add(this.lblNotificationsHint);
            this.pnlGeneralSettings.Controls.Add(this.lblTheme);
            this.pnlGeneralSettings.Controls.Add(this.cmbTheme);
            this.pnlGeneralSettings.BackColor = System.Drawing.Color.Transparent;
            this.pnlGeneralSettings.BorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(56)))), ((int)(((byte)(43)))), ((int)(((byte)(99)))));
            this.pnlGeneralSettings.BorderRadius = 16;
            this.pnlGeneralSettings.BorderThickness = 1F;
            this.pnlGeneralSettings.FillColor = System.Drawing.Color.FromArgb(((int)(((byte)(27)))), ((int)(((byte)(21)))), ((int)(((byte)(56)))));
            this.pnlGeneralSettings.Location = new System.Drawing.Point(596, 100);
            this.pnlGeneralSettings.Padding = new System.Windows.Forms.Padding(0, 0, 0, 0);
            this.pnlGeneralSettings.Size = new System.Drawing.Size(550, 260);
            this.pnlGeneralSettings.Name = "pnlGeneralSettings";
            this.pnlGeneralSettings.TabIndex = 4;
            // 
            // lblGeneralSettingsIcon
            // 
            this.lblGeneralSettingsIcon.AutoSize = true;
            this.lblGeneralSettingsIcon.BackColor = System.Drawing.Color.Transparent;
            this.lblGeneralSettingsIcon.Font = new System.Drawing.Font("Segoe MDL2 Assets", 15F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblGeneralSettingsIcon.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(192)))), ((int)(((byte)(132)))), ((int)(((byte)(252)))));
            this.lblGeneralSettingsIcon.Location = new System.Drawing.Point(20, 20);
            this.lblGeneralSettingsIcon.Size = new System.Drawing.Size(28, 32);
            this.lblGeneralSettingsIcon.Text = "\uE713";
            this.lblGeneralSettingsIcon.UseMnemonic = false;
            this.lblGeneralSettingsIcon.Name = "lblGeneralSettingsIcon";
            this.lblGeneralSettingsIcon.TabIndex = 0;
            // 
            // lblGeneralSettingsTitle
            // 
            this.lblGeneralSettingsTitle.AutoSize = true;
            this.lblGeneralSettingsTitle.BackColor = System.Drawing.Color.Transparent;
            this.lblGeneralSettingsTitle.Font = new System.Drawing.Font("Segoe UI", 12F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.lblGeneralSettingsTitle.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.lblGeneralSettingsTitle.Location = new System.Drawing.Point(48, 14);
            this.lblGeneralSettingsTitle.Size = new System.Drawing.Size(71, 26);
            this.lblGeneralSettingsTitle.Text = "General";
            this.lblGeneralSettingsTitle.UseMnemonic = false;
            this.lblGeneralSettingsTitle.Name = "lblGeneralSettingsTitle";
            this.lblGeneralSettingsTitle.TabIndex = 1;
            // 
            // chkNotifications
            // 
            this.chkNotifications.AutoSize = true;
            this.chkNotifications.BackColor = System.Drawing.Color.Transparent;
            this.chkNotifications.Checked = true;
            this.chkNotifications.CheckState = System.Windows.Forms.CheckState.Checked;
            this.chkNotifications.Cursor = System.Windows.Forms.Cursors.Hand;
            this.chkNotifications.Font = new System.Drawing.Font("Segoe UI", 10F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.chkNotifications.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.chkNotifications.Location = new System.Drawing.Point(20, 66);
            this.chkNotifications.Size = new System.Drawing.Size(170, 23);
            this.chkNotifications.Text = "Enable notifications";
            this.chkNotifications.UseVisualStyleBackColor = true;
            this.chkNotifications.Name = "chkNotifications";
            this.chkNotifications.TabIndex = 2;
            // 
            // lblNotificationsHint
            // 
            this.lblNotificationsHint.AutoSize = true;
            this.lblNotificationsHint.BackColor = System.Drawing.Color.Transparent;
            this.lblNotificationsHint.Font = new System.Drawing.Font("Segoe UI", 8.5F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblNotificationsHint.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(165)))), ((int)(((byte)(161)))), ((int)(((byte)(194)))));
            this.lblNotificationsHint.Location = new System.Drawing.Point(42, 94);
            this.lblNotificationsHint.Size = new System.Drawing.Size(273, 20);
            this.lblNotificationsHint.Text = "Show a message when lights or security change";
            this.lblNotificationsHint.UseMnemonic = false;
            this.lblNotificationsHint.Name = "lblNotificationsHint";
            this.lblNotificationsHint.TabIndex = 3;
            // 
            // lblTheme
            // 
            this.lblTheme.AutoSize = true;
            this.lblTheme.BackColor = System.Drawing.Color.Transparent;
            this.lblTheme.Font = new System.Drawing.Font("Segoe UI", 10F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.lblTheme.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.lblTheme.Location = new System.Drawing.Point(20, 142);
            this.lblTheme.Size = new System.Drawing.Size(41, 23);
            this.lblTheme.Text = "Theme";
            this.lblTheme.UseMnemonic = false;
            this.lblTheme.Name = "lblTheme";
            this.lblTheme.TabIndex = 4;
            // 
            // cmbTheme
            // 
            this.cmbTheme.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(21)))), ((int)(((byte)(17)))), ((int)(((byte)(46)))));
            this.cmbTheme.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.cmbTheme.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.cmbTheme.Font = new System.Drawing.Font("Segoe UI", 10.5F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
            this.cmbTheme.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.cmbTheme.FormattingEnabled = true;
            this.cmbTheme.Location = new System.Drawing.Point(20, 170);
            this.cmbTheme.Size = new System.Drawing.Size(300, 27);
            this.cmbTheme.Items.AddRange(new object[] {
            "Dark Purple",
            "Midnight Blue",
            "Deep Violet"});
            this.cmbTheme.Name = "cmbTheme";
            this.cmbTheme.TabIndex = 5;
            // 
            // btnSaveSettings
            // 
            this.btnSaveSettings.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(124)))), ((int)(((byte)(58)))), ((int)(((byte)(237)))));
            this.btnSaveSettings.Cursor = System.Windows.Forms.Cursors.Hand;
            this.btnSaveSettings.FlatAppearance.BorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(124)))), ((int)(((byte)(58)))), ((int)(((byte)(237)))));
            this.btnSaveSettings.FlatAppearance.BorderSize = 0;
            this.btnSaveSettings.FlatAppearance.MouseDownBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(109)))), ((int)(((byte)(40)))), ((int)(((byte)(217)))));
            this.btnSaveSettings.FlatAppearance.MouseOverBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(139)))), ((int)(((byte)(92)))), ((int)(((byte)(246)))));
            this.btnSaveSettings.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnSaveSettings.Font = new System.Drawing.Font("Segoe UI", 9.75F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.btnSaveSettings.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(248)))), ((int)(((byte)(250)))), ((int)(((byte)(252)))));
            this.btnSaveSettings.Image = global::WinFormsApp2.Properties.Resources.btn_save;
            this.btnSaveSettings.ImageAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this.btnSaveSettings.Location = new System.Drawing.Point(24, 384);
            this.btnSaveSettings.Size = new System.Drawing.Size(170, 44);
            this.btnSaveSettings.Text = "Save Settings";
            this.btnSaveSettings.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this.btnSaveSettings.TextImageRelation = System.Windows.Forms.TextImageRelation.ImageBeforeText;
            this.btnSaveSettings.UseVisualStyleBackColor = false;
            this.btnSaveSettings.Name = "btnSaveSettings";
            this.btnSaveSettings.TabIndex = 5;
            this.btnSaveSettings.Click += new System.EventHandler(this.btnSaveSettings_Click);
            // 
            // btnResetSettings
            // 
            this.btnResetSettings.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(21)))), ((int)(((byte)(17)))), ((int)(((byte)(46)))));
            this.btnResetSettings.Cursor = System.Windows.Forms.Cursors.Hand;
            this.btnResetSettings.FlatAppearance.BorderColor = System.Drawing.Color.FromArgb(((int)(((byte)(56)))), ((int)(((byte)(43)))), ((int)(((byte)(99)))));
            this.btnResetSettings.FlatAppearance.BorderSize = 1;
            this.btnResetSettings.FlatAppearance.MouseDownBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(42)))), ((int)(((byte)(33)))), ((int)(((byte)(86)))));
            this.btnResetSettings.FlatAppearance.MouseOverBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(34)))), ((int)(((byte)(27)))), ((int)(((byte)(69)))));
            this.btnResetSettings.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnResetSettings.Font = new System.Drawing.Font("Segoe UI", 9.75F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.btnResetSettings.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(216)))), ((int)(((byte)(204)))), ((int)(((byte)(255)))));
            this.btnResetSettings.Image = global::WinFormsApp2.Properties.Resources.btn_reset;
            this.btnResetSettings.ImageAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this.btnResetSettings.Location = new System.Drawing.Point(210, 384);
            this.btnResetSettings.Size = new System.Drawing.Size(170, 44);
            this.btnResetSettings.Text = "Reset Settings";
            this.btnResetSettings.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            this.btnResetSettings.TextImageRelation = System.Windows.Forms.TextImageRelation.ImageBeforeText;
            this.btnResetSettings.UseVisualStyleBackColor = false;
            this.btnResetSettings.Name = "btnResetSettings";
            this.btnResetSettings.TabIndex = 6;
            this.btnResetSettings.Click += new System.EventHandler(this.btnResetSettings_Click);
            // 
            // lblSaveStatus
            // 
            this.lblSaveStatus.AutoSize = true;
            this.lblSaveStatus.BackColor = System.Drawing.Color.Transparent;
            this.lblSaveStatus.Font = new System.Drawing.Font("Segoe UI", 10F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point);
            this.lblSaveStatus.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(34)))), ((int)(((byte)(230)))), ((int)(((byte)(168)))));
            this.lblSaveStatus.Location = new System.Drawing.Point(400, 396);
            this.lblSaveStatus.Size = new System.Drawing.Size(6, 23);
            this.lblSaveStatus.Text = "";
            this.lblSaveStatus.UseMnemonic = false;
            this.lblSaveStatus.Name = "lblSaveStatus";
            this.lblSaveStatus.TabIndex = 7;
            // 
            // SettingsUserControl
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(9)))), ((int)(((byte)(8)))), ((int)(((byte)(23)))));
            this.Controls.Add(this.pnlTitleIcon);
            this.Controls.Add(this.lblTitle);
            this.Controls.Add(this.lblSubtitle);
            this.Controls.Add(this.pnlLightingSettings);
            this.Controls.Add(this.pnlGeneralSettings);
            this.Controls.Add(this.btnSaveSettings);
            this.Controls.Add(this.btnResetSettings);
            this.Controls.Add(this.lblSaveStatus);
            this.Size = new System.Drawing.Size(1170, 750);
            this.Name = "SettingsUserControl";
            ((System.ComponentModel.ISupportInitialize)(this.trackDefaultBrightness)).EndInit();
            this.pnlTitleIcon.ResumeLayout(false);
            this.pnlTitleIcon.PerformLayout();
            this.pnlLightingSettings.ResumeLayout(false);
            this.pnlLightingSettings.PerformLayout();
            this.pnlGeneralSettings.ResumeLayout(false);
            this.pnlGeneralSettings.PerformLayout();
            this.ResumeLayout(false);
            this.PerformLayout();

        }

        #endregion

        private WinFormsApp2.Controls.RoundedPanel pnlTitleIcon;
        private System.Windows.Forms.Label lblTitleIcon;
        private System.Windows.Forms.Label lblTitle;
        private System.Windows.Forms.Label lblSubtitle;
        private WinFormsApp2.Controls.RoundedPanel pnlLightingSettings;
        private System.Windows.Forms.Label lblLightingSettingsIcon;
        private System.Windows.Forms.Label lblLightingSettingsTitle;
        private System.Windows.Forms.Label lblDefaultBrightness;
        private System.Windows.Forms.Label lblDefaultBrightnessValue;
        private System.Windows.Forms.TrackBar trackDefaultBrightness;
        private System.Windows.Forms.Label lblDefaultBrightnessHint;
        private System.Windows.Forms.CheckBox chkAutoOff;
        private System.Windows.Forms.Label lblAutoOffHint;
        private WinFormsApp2.Controls.RoundedPanel pnlGeneralSettings;
        private System.Windows.Forms.Label lblGeneralSettingsIcon;
        private System.Windows.Forms.Label lblGeneralSettingsTitle;
        private System.Windows.Forms.CheckBox chkNotifications;
        private System.Windows.Forms.Label lblNotificationsHint;
        private System.Windows.Forms.Label lblTheme;
        private System.Windows.Forms.ComboBox cmbTheme;
        private System.Windows.Forms.Button btnSaveSettings;
        private System.Windows.Forms.Button btnResetSettings;
        private System.Windows.Forms.Label lblSaveStatus;
    }
}
```

### `Popups/RoomControlDialog.cs`

```csharp
namespace SmartHomeRooms;

public partial class RoomControlDialog : Form
{
    public string SelectedAction => cmbAction.SelectedItem?.ToString() ?? "";

    public RoomControlDialog()
    {
        InitializeComponent();
        WinFormsApp2.Controls.RoundedUIHelper.ApplyToForm(this, popup: true);
    }

    public RoomControlDialog(string roomName) : this()
    {
        lblTitle.Text = $"More controls — {roomName}";
        Text = $"Smart Home — {roomName}";
    }
}
```

### `Popups/RoomControlDialog.Designer.cs`

```csharp
namespace SmartHomeRooms;

partial class RoomControlDialog
{
    private System.ComponentModel.IContainer components = null;
    private Label lblTitle;
    private Label lblAction;
    private ComboBox cmbAction;
    private Button btnCancel;
    private Button btnSave;

    protected override void Dispose(bool disposing)
    {
        if (disposing && (components != null))
            components.Dispose();
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        lblTitle = new Label();
        lblAction = new Label();
        cmbAction = new ComboBox();
        btnCancel = new Button();
        btnSave = new Button();
        SuspendLayout();

        BackColor = Color.FromArgb(26, 26, 46);
        ClientSize = new Size(420, 280);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        Text = "Smart Home";

        lblTitle.AutoSize = true;
        lblTitle.Font = new Font("Segoe UI", 12F, FontStyle.Bold);
        lblTitle.ForeColor = Color.White;
        lblTitle.Location = new Point(24, 20);
        lblTitle.Text = "More controls";

        lblAction.AutoSize = true;
        lblAction.ForeColor = Color.FromArgb(180, 180, 200);
        lblAction.Location = new Point(24, 64);
        lblAction.Text = "Choose action:";

        cmbAction.DropDownStyle = ComboBoxStyle.DropDownList;
        cmbAction.FormattingEnabled = true;
        cmbAction.Items.AddRange(new object[]
        {
            "Turn all lights ON",
            "Turn all lights OFF",
            "Set temperature 22°C",
            "Night mode"
        });
        cmbAction.Location = new Point(24, 88);
        cmbAction.Size = new Size(360, 23);
        cmbAction.SelectedIndex = 0;

        btnCancel.DialogResult = DialogResult.Cancel;
        btnCancel.FlatStyle = FlatStyle.Flat;
        btnCancel.ForeColor = Color.White;
        btnCancel.BackColor = Color.FromArgb(55, 55, 85);
        btnCancel.FlatAppearance.BorderSize = 0;
        btnCancel.Location = new Point(24, 220);
        btnCancel.Size = new Size(100, 36);
        btnCancel.Text = "Cancel";

        btnSave.DialogResult = DialogResult.OK;
        btnSave.FlatStyle = FlatStyle.Flat;
        btnSave.ForeColor = Color.White;
        btnSave.BackColor = Color.FromArgb(108, 92, 231);
        btnSave.FlatAppearance.BorderSize = 0;
        btnSave.Location = new Point(284, 220);
        btnSave.Size = new Size(100, 36);
        btnSave.Text = "Save";

        AcceptButton = btnSave;
        CancelButton = btnCancel;
        Controls.Add(lblTitle);
        Controls.Add(lblAction);
        Controls.Add(cmbAction);
        Controls.Add(btnCancel);
        Controls.Add(btnSave);
        ResumeLayout(false);
        PerformLayout();
    }
}
```

### `UserControls/LightingVisualizationControl.cs`

```csharp
using System;
using System.Drawing;
using System.Windows.Forms;
using WinFormsApp2.classes;
using WinFormsApp2.Controls;

namespace WinFormsApp2.UserControls
{
    /// <summary>
    /// Composite UserControl that hosts the GDI+ lighting visualizations:
    ///   - LightSourcePanel  (interactive glowing circles for each room)
    ///   - LightingGraphPanel (brightness-history line graph + room bar chart)
    /// Receives the same database snapshot as the cards and summary.
    /// </summary>
    public class LightingVisualizationControl : UserControl
    {
        private readonly LightSourcePanel lightSourcePanel;
        private readonly LightingGraphPanel graphPanel;

        public LightingVisualizationControl()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint, true);

            BackColor = Color.FromArgb(9, 8, 23);

            // ---- Light source circles (top row) ----
            lightSourcePanel = new LightSourcePanel
            {
                Location = new Point(0, 0),
                Size = new Size(1300, 200)
            };

            // ---- Line graph + bar chart (bottom row) ----
            graphPanel = new LightingGraphPanel
            {
                Location = new Point(0, 210),
                Size = new Size(1300, 250)
            };

            Controls.Add(lightSourcePanel);
            Controls.Add(graphPanel);

            // Wire cross-panel interaction
            lightSourcePanel.RoomSelected += (s, roomIndex) =>
            {
                if (graphPanel.HighlightedRoom == roomIndex)
                {
                    graphPanel.HighlightedRoom = -1;
                }
                else
                {
                    graphPanel.HighlightedRoom = roomIndex;
                }
            };

            graphPanel.BarClicked += (s, roomIndex) =>
            {
                lightSourcePanel.SelectedIndex = roomIndex;
                if (graphPanel.HighlightedRoom == roomIndex)
                    graphPanel.HighlightedRoom = -1;
                else
                    graphPanel.HighlightedRoom = roomIndex;
            };

        }

        internal void ShowSnapshot(IReadOnlyList<RoomData> rooms, IEnumerable<int[]> history)
        {
            lightSourcePanel.Rooms = graphPanel.Rooms = rooms;
            if (lightSourcePanel.SelectedIndex >= rooms.Count)
                lightSourcePanel.SelectedIndex = -1;
            graphPanel.ShowHistory(history);
            lightSourcePanel.Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (lightSourcePanel == null || graphPanel == null) return;

            int w = ClientSize.Width;
            int topHeight = Math.Max(180, (int)(ClientSize.Height * 0.42));
            int gap = 10;
            int bottomHeight = Math.Max(0, ClientSize.Height - topHeight - gap);

            lightSourcePanel.SetBounds(0, 0, w, topHeight);
            graphPanel.SetBounds(0, topHeight + gap, w, bottomHeight);
        }

    }
}
```

### `Controls/LightSourcePanel.cs`

```csharp
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using WinFormsApp2.classes;

namespace WinFormsApp2.Controls
{
    /// <summary>
    /// GDI+ panel that draws each room as a glowing light-source circle.
    /// Circle size and glow intensity are proportional to the room's brightness.
    /// Clicking a circle raises the <see cref="RoomSelected"/> event.
    /// Hovering shows a tooltip with room details.
    /// </summary>
    public class LightSourcePanel : Control
    {
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        internal IReadOnlyList<RoomData> Rooms { get; set; } = Array.Empty<RoomData>();

        // Index of the room currently under the mouse (-1 = none)
        private int hoveredIndex = -1;

        // Index of the room that the user clicked (-1 = none)
        private int selectedIndex = -1;

        /// <summary>Raised when the user clicks one of the room circles.</summary>
        public event EventHandler<int>? RoomSelected;

        public LightSourcePanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);

            BackColor = Color.Transparent;
        }

        /// <summary>Gets or sets which room is currently selected (highlighted).</summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        [Browsable(false)]
        public int SelectedIndex
        {
            get => selectedIndex;
            set { selectedIndex = value; Invalidate(); }
        }

        // ---- layout helpers ----

        private List<RectangleF> GetCircleBounds()
        {
            List<RectangleF> list = new List<RectangleF>();
            int count = Rooms.Count;
            if (count == 0) return list;

            float cellW = (float)Width / count;
            float maxRadius = Math.Min(cellW, Height) * 0.35f;

            for (int i = 0; i < count; i++)
            {
                RoomData room = Rooms[i];
                float ratio = room.IsOn ? Math.Max(room.Brightness / 100f, 0.15f) : 0.15f;
                float radius = maxRadius * ratio;
                float cx = cellW * i + cellW / 2f;
                float cy = Height / 2f;
                list.Add(new RectangleF(cx - radius, cy - radius, radius * 2, radius * 2));
            }
            return list;
        }

        // ---- painting ----

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            // Dark card background (rounded rectangle)
            Rectangle bgRect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath bgPath = RoundedUIHelper.CreatePath(bgRect, RoundedUIHelper.ScaleRadius(this, RoundedUIHelper.CardRadius)))
            using (SolidBrush bgBrush = new SolidBrush(AppColors.CardBackground))
            {
                g.FillPath(bgBrush, bgPath);
            }
            using (GraphicsPath bgPath = RoundedUIHelper.CreatePath(bgRect, RoundedUIHelper.ScaleRadius(this, RoundedUIHelper.CardRadius)))
            using (Pen borderPen = new Pen(AppColors.Border, 1f))
            {
                g.DrawPath(borderPen, bgPath);
            }

            // Title
            using (Font titleFont = new Font("Segoe UI", 11f, FontStyle.Bold))
            using (SolidBrush titleBrush = new SolidBrush(AppColors.PrimaryText))
            {
                g.DrawString("Light Sources Overview", titleFont, titleBrush, 18, 12);
            }

            List<RectangleF> bounds = GetCircleBounds();
            int count = Rooms.Count;

            // Per-room color palette
            Color[] palette = {
                Color.FromArgb(168, 85, 247),   // Purple
                Color.FromArgb(59, 130, 246),    // Blue
                Color.FromArgb(34, 211, 238),    // Cyan
                Color.FromArgb(34, 197, 94)      // Green
            };

            for (int i = 0; i < count && i < bounds.Count; i++)
            {
                RoomData room = Rooms[i];
                RectangleF rect = bounds[i];
                Color baseColor = room.IsOn ? room.LightColor : Color.FromArgb(60, 55, 85);
                if (i < palette.Length && room.IsOn && room.LightColor == AppColors.PrimaryPurple)
                {
                    baseColor = palette[i];
                }

                float cx = rect.X + rect.Width / 2f;
                float cy = rect.Y + rect.Height / 2f;

                // Outer glow (only when on)
                if (room.IsOn && rect.Width > 4)
                {
                    float glowRadius = rect.Width * 0.9f;
                    RectangleF glowRect = new RectangleF(cx - glowRadius, cy - glowRadius, glowRadius * 2, glowRadius * 2);
                    if (glowRect.Width > 0 && glowRect.Height > 0)
                    {
                        using (GraphicsPath glowPath = new GraphicsPath())
                        {
                            glowPath.AddEllipse(glowRect);
                            using (PathGradientBrush glowBrush = new PathGradientBrush(glowPath))
                            {
                                glowBrush.CenterColor = Color.FromArgb(60, baseColor);
                                glowBrush.SurroundColors = new[] { Color.FromArgb(0, baseColor) };
                                g.FillPath(glowBrush, glowPath);
                            }
                        }
                    }
                }

                // Main circle
                if (rect.Width > 0 && rect.Height > 0)
                {
                    int alpha = room.IsOn ? 50 + (int)(room.Brightness * 2.05) : 40;
                    using (SolidBrush fill = new SolidBrush(Color.FromArgb(alpha, baseColor)))
                    {
                        g.FillEllipse(fill, rect);
                    }

                    // Highlight ring for hovered / selected
                    Color ringColor = baseColor;
                    float ringWidth = 2f;
                    if (i == selectedIndex)
                    {
                        ringColor = AppColors.FavoriteYellow;
                        ringWidth = 3f;
                    }
                    else if (i == hoveredIndex)
                    {
                        ringWidth = 2.5f;
                    }
                    using (Pen ringPen = new Pen(Color.FromArgb(180, ringColor), ringWidth))
                    {
                        g.DrawEllipse(ringPen, rect);
                    }
                }

                // Room name below the circle
                using (Font nameFont = new Font("Segoe UI", 9f))
                using (SolidBrush nameBrush = new SolidBrush(AppColors.SecondaryText))
                using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center })
                {
                    float labelY = rect.Bottom + 8;
                    g.DrawString(room.Name, nameFont, nameBrush, cx, labelY, sf);
                }

                // Brightness % inside the circle
                if (rect.Width > 30)
                {
                    string text = room.IsOn ? room.Brightness + "%" : "OFF";
                    using (Font valFont = new Font("Segoe UI", 9f, FontStyle.Bold))
                    using (SolidBrush valBrush = new SolidBrush(AppColors.PrimaryText))
                    using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    {
                        g.DrawString(text, valFont, valBrush, rect, sf);
                    }
                }
            }

            // Tooltip on hover
            if (hoveredIndex >= 0 && hoveredIndex < count)
            {
                RoomData hRoom = Rooms[hoveredIndex];
                string tip = $"{hRoom.Name}\nBrightness: {hRoom.Brightness}%\nStatus: {(hRoom.IsOn ? "On" : "Off")}\nPower: {hRoom.GetWatts():F1} W";

                using (Font tipFont = new Font("Segoe UI", 9f))
                {
                    SizeF tipSize = g.MeasureString(tip, tipFont);
                    RectangleF hRect = bounds[hoveredIndex];
                    float tx = hRect.X + hRect.Width / 2f - tipSize.Width / 2f;
                    float ty = hRect.Y - tipSize.Height - 12;
                    if (ty < 0) ty = hRect.Bottom + 30;

                    RectangleF tipBg = new RectangleF(tx - 6, ty - 4, tipSize.Width + 12, tipSize.Height + 8);
                    using (SolidBrush tipBgBr = new SolidBrush(Color.FromArgb(220, 21, 17, 46)))
                    using (Pen tipBorder = new Pen(AppColors.Border))
                    {
                        g.FillRectangle(tipBgBr, tipBg);
                        g.DrawRectangle(tipBorder, tipBg.X, tipBg.Y, tipBg.Width, tipBg.Height);
                    }
                    using (SolidBrush tipTextBr = new SolidBrush(AppColors.PrimaryText))
                    {
                        g.DrawString(tip, tipFont, tipTextBr, tx, ty);
                    }
                }
            }
        }

        // ---- mouse interaction ----

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int newHover = HitTest(e.Location);
            if (newHover != hoveredIndex)
            {
                hoveredIndex = newHover;
                Cursor = hoveredIndex >= 0 ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hoveredIndex >= 0)
            {
                hoveredIndex = -1;
                Cursor = Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            int clicked = HitTest(e.Location);
            if (clicked >= 0)
            {
                selectedIndex = clicked;
                Invalidate();
                RoomSelected?.Invoke(this, clicked);
            }
        }

        private int HitTest(Point pt)
        {
            List<RectangleF> bounds = GetCircleBounds();
            for (int i = 0; i < bounds.Count; i++)
            {
                RectangleF r = bounds[i];
                float hitRadius = Math.Max(r.Width / 2f, 15f) + 6;
                float cx = r.X + r.Width / 2f;
                float cy = r.Y + r.Height / 2f;
                float dx = pt.X - cx;
                float dy = pt.Y - cy;
                if (dx * dx + dy * dy <= hitRadius * hitRadius)
                    return i;
            }
            return -1;
        }
    }
}
```

### `Controls/LightingGraphPanel.cs`

```csharp
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using WinFormsApp2.classes;

namespace WinFormsApp2.Controls
{
    /// <summary>
    /// GDI+ panel that draws a real-time line graph of brightness history
    /// and a bar chart comparing room brightness side by side.
    /// </summary>
    public class LightingGraphPanel : Control
    {
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        internal IReadOnlyList<RoomData> Rooms { get; set; } = Array.Empty<RoomData>();

        private readonly List<int[]> brightnessHistory = new List<int[]>();
        private const int MaxHistoryPoints = 40;

        private int highlightedRoom = -1;
        private int hoveredBar = -1;

        /// <summary>Raised when the user clicks a bar in the bar chart.</summary>
        public event EventHandler<int>? BarClicked;

        public LightingGraphPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);

            BackColor = Color.Transparent;
        }

        /// <summary>Gets or sets the room index highlighted on the line graph. -1 shows all.</summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        [Browsable(false)]
        public int HighlightedRoom
        {
            get => highlightedRoom;
            set { highlightedRoom = value; Invalidate(); }
        }

        internal void ShowHistory(IEnumerable<int[]> samples)
        {
            brightnessHistory.Clear();
            brightnessHistory.AddRange(samples.TakeLast(MaxHistoryPoints));
            if (HighlightedRoom >= Rooms.Count)
                HighlightedRoom = -1;
            Invalidate();
        }

        private static readonly Color[] Palette = {
            Color.FromArgb(168, 85, 247),   // Purple  - Living Room
            Color.FromArgb(59, 130, 246),   // Blue    - Bedroom
            Color.FromArgb(34, 211, 238),   // Cyan    - Kitchen
            Color.FromArgb(34, 197, 94)     // Green   - Bathroom
        };

        private Color RoomColor(int index)
        {
            if (index >= 0 && index < Palette.Length) return Palette[index];
            return AppColors.NeonViolet;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int midX = Width / 2 - 6;

            DrawLineGraph(g, new Rectangle(0, 0, midX, Height));
            DrawBarChart(g, new Rectangle(midX + 12, 0, Width - midX - 12, Height));
        }

        private void DrawLineGraph(Graphics g, Rectangle area)
        {
            using (GraphicsPath bgPath = RoundedPanel.GetRoundedRectPath(area, 16))
            using (SolidBrush bgBrush = new SolidBrush(AppColors.CardBackground))
            {
                g.FillPath(bgBrush, bgPath);
            }
            using (GraphicsPath bgPath = RoundedPanel.GetRoundedRectPath(area, 16))
            using (Pen borderPen = new Pen(AppColors.Border, 1f))
            {
                g.DrawPath(borderPen, bgPath);
            }

            using (Font titleFont = new Font("Segoe UI", 11f, FontStyle.Bold))
            using (SolidBrush titleBrush = new SolidBrush(AppColors.PrimaryText))
            {
                g.DrawString("Brightness History", titleFont, titleBrush, area.X + 14, area.Y + 10);
            }

            int pad = 14;
            Rectangle graphRect = new Rectangle(area.X + pad + 30, area.Y + 42, area.Width - pad * 2 - 30, area.Height - 72);
            if (graphRect.Width <= 0 || graphRect.Height <= 0) return;

            using (Pen gridPen = new Pen(Color.FromArgb(40, AppColors.SecondaryText), 1f))
            using (Font labelFont = new Font("Segoe UI", 7.5f))
            using (SolidBrush labelBrush = new SolidBrush(AppColors.SecondaryText))
            {
                for (int v = 0; v <= 100; v += 25)
                {
                    float y = graphRect.Bottom - (v / 100f) * graphRect.Height;
                    g.DrawLine(gridPen, graphRect.Left, y, graphRect.Right, y);
                    g.DrawString(v.ToString(), labelFont, labelBrush, area.X + pad, y - 7);
                }
            }

            if (brightnessHistory.Count < 2) 
            {
                using (Font msgFont = new Font("Segoe UI", 9f))
                using (SolidBrush msgBrush = new SolidBrush(AppColors.SecondaryText))
                using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    g.DrawString("Change lighting values\nto see the history graph", msgFont, msgBrush,
                        graphRect, sf);
                }
                return;
            }

            int roomCount = Rooms.Count;
            float stepX = (float)graphRect.Width / (brightnessHistory.Count - 1);

            for (int r = 0; r < roomCount; r++)
            {
                if (highlightedRoom >= 0 && highlightedRoom != r) continue;

                Color lineColor = RoomColor(r);
                int alpha = (highlightedRoom >= 0 && highlightedRoom == r) ? 255 : 180;

                using (Pen linePen = new Pen(Color.FromArgb(alpha, lineColor), 2.5f))
                {
                    linePen.LineJoin = LineJoin.Round;
                    PointF[] points = new PointF[brightnessHistory.Count];
                    for (int p = 0; p < brightnessHistory.Count; p++)
                    {
                        int val = (r < brightnessHistory[p].Length) ? brightnessHistory[p][r] : 0;
                        float px = graphRect.Left + p * stepX;
                        float py = graphRect.Bottom - (val / 100f) * graphRect.Height;
                        points[p] = new PointF(px, py);
                    }
                    if (points.Length >= 2)
                    {
                        g.DrawLines(linePen, points);
                    }

                    foreach (PointF pt in points)
                    {
                        using (SolidBrush dotBrush = new SolidBrush(lineColor))
                        {
                            g.FillEllipse(dotBrush, pt.X - 3, pt.Y - 3, 6, 6);
                        }
                    }
                }
            }

            float legendX = graphRect.Left;
            float legendY = graphRect.Bottom + 8;
            using (Font legendFont = new Font("Segoe UI", 7.5f))
            {
                for (int r = 0; r < roomCount; r++)
                {
                    Color c = RoomColor(r);
                    using (SolidBrush dot = new SolidBrush(c))
                    using (SolidBrush txt = new SolidBrush(AppColors.SecondaryText))
                    {
                        g.FillEllipse(dot, legendX, legendY + 2, 8, 8);
                        g.DrawString(Rooms[r].Name, legendFont, txt, legendX + 12, legendY);
                        legendX += g.MeasureString(Rooms[r].Name, legendFont).Width + 20;
                    }
                }
            }
        }

        private void DrawBarChart(Graphics g, Rectangle area)
        {
            using (GraphicsPath bgPath = RoundedPanel.GetRoundedRectPath(area, 16))
            using (SolidBrush bgBrush = new SolidBrush(AppColors.CardBackground))
            {
                g.FillPath(bgBrush, bgPath);
            }
            using (GraphicsPath bgPath = RoundedPanel.GetRoundedRectPath(area, 16))
            using (Pen borderPen = new Pen(AppColors.Border, 1f))
            {
                g.DrawPath(borderPen, bgPath);
            }

            using (Font titleFont = new Font("Segoe UI", 11f, FontStyle.Bold))
            using (SolidBrush titleBrush = new SolidBrush(AppColors.PrimaryText))
            {
                g.DrawString("Room Comparison", titleFont, titleBrush, area.X + 14, area.Y + 10);
            }

            int count = Rooms.Count;
            if (count == 0) return;

            int pad = 18;
            Rectangle chartRect = new Rectangle(area.X + pad, area.Y + 44, area.Width - pad * 2, area.Height - 76);
            if (chartRect.Width <= 0 || chartRect.Height <= 0) return;

            float barWidth = (float)chartRect.Width / count * 0.6f;
            float gap = (float)chartRect.Width / count;

            using (Pen gridPen = new Pen(Color.FromArgb(30, AppColors.SecondaryText), 1f))
            {
                for (int v = 0; v <= 100; v += 25)
                {
                    float y = chartRect.Bottom - (v / 100f) * chartRect.Height;
                    g.DrawLine(gridPen, chartRect.Left, y, chartRect.Right, y);
                }
            }

            barRects.Clear();

            for (int i = 0; i < count; i++)
            {
                RoomData room = Rooms[i];
                Color barColor = RoomColor(i);
                float barHeight = (room.Brightness / 100f) * chartRect.Height;
                float bx = chartRect.Left + gap * i + (gap - barWidth) / 2;
                float by = chartRect.Bottom - barHeight;

                RectangleF barRect = new RectangleF(bx, by, barWidth, barHeight);
                barRects.Add(barRect);

                if (barHeight > 1)
                {
                    RectangleF gradientRect = new RectangleF(bx, by, barWidth, Math.Max(barHeight, 2));
                    using (LinearGradientBrush grad = new LinearGradientBrush(
                        gradientRect,
                        Color.FromArgb(i == hoveredBar ? 255 : 200, barColor),
                        Color.FromArgb(i == hoveredBar ? 200 : 100, barColor),
                        LinearGradientMode.Vertical))
                    {
                        using (GraphicsPath barPath = new GraphicsPath())
                        {
                            float r = Math.Min(6, barWidth / 2);
                            barPath.AddArc(bx, by, r * 2, r * 2, 180, 90);
                            barPath.AddArc(bx + barWidth - r * 2, by, r * 2, r * 2, 270, 90);
                            barPath.AddLine(bx + barWidth, by + r, bx + barWidth, chartRect.Bottom);
                            barPath.AddLine(bx + barWidth, chartRect.Bottom, bx, chartRect.Bottom);
                            barPath.CloseFigure();
                            g.FillPath(grad, barPath);
                        }
                    }
                }

                string valText = room.Brightness + "%";
                using (Font valFont = new Font("Segoe UI", 8.5f, FontStyle.Bold))
                using (SolidBrush valBrush = new SolidBrush(AppColors.PrimaryText))
                using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center })
                {
                    g.DrawString(valText, valFont, valBrush, bx + barWidth / 2, by - 18, sf);
                }

                string wattText = room.GetWatts().ToString("F1") + "W";
                using (Font wattFont = new Font("Segoe UI", 7f))
                using (SolidBrush wattBrush = new SolidBrush(AppColors.SecondaryText))
                using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center })
                {
                    g.DrawString(wattText, wattFont, wattBrush, bx + barWidth / 2, by - 6, sf);
                }

                using (Font nameFont = new Font("Segoe UI", 8f))
                using (SolidBrush nameBrush = new SolidBrush(AppColors.SecondaryText))
                using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center })
                {
                    g.DrawString(room.Name, nameFont, nameBrush, bx + barWidth / 2, chartRect.Bottom + 6, sf);
                }

                Color dotColor = room.IsOn ? AppColors.OnlineGreen : Color.FromArgb(107, 102, 144);
                using (SolidBrush dotBrush = new SolidBrush(dotColor))
                {
                    float dotX = bx + barWidth / 2 - 4;
                    float dotY = chartRect.Bottom + 24;
                    g.FillEllipse(dotBrush, dotX, dotY, 8, 8);
                }
            }
        }

        private readonly List<RectangleF> barRects = new List<RectangleF>();

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int newHover = BarHitTest(e.Location);
            if (newHover != hoveredBar)
            {
                hoveredBar = newHover;
                Cursor = hoveredBar >= 0 ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hoveredBar >= 0)
            {
                hoveredBar = -1;
                Cursor = Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            int clicked = BarHitTest(e.Location);
            if (clicked >= 0)
            {
                BarClicked?.Invoke(this, clicked);
            }
        }

        private int BarHitTest(Point pt)
        {
            for (int i = 0; i < barRects.Count; i++)
            {
                RectangleF r = barRects[i];
                RectangleF hitArea = new RectangleF(r.X - 4, 0, r.Width + 8, Height);
                if (hitArea.Contains(pt)) return i;
            }
            return -1;
        }
    }
}
```

### `Controls/GradientBar.cs`

```csharp
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.ComponentModel;

namespace WinFormsApp2.Controls
{
    // A rainbow color bar. Click on it to pick a custom color.
    public class GradientBar : Control
    {
        // The colors of the bar from left to right
        private readonly Color[] colors =
        {
            Color.FromArgb(124, 58, 237),   // purple
            Color.FromArgb(59, 130, 246),   // blue
            Color.FromArgb(6, 182, 212),    // cyan
            Color.FromArgb(16, 185, 129),   // green
            Color.FromArgb(245, 158, 11),   // yellow
            Color.FromArgb(249, 115, 22),   // orange
            Color.FromArgb(236, 72, 153)    // pink
        };

        private float markerPosition = 0f;

        // Raised when the user clicks on the bar
        public event EventHandler ColorPicked;

        public Color PickedColor { get; private set; } = Color.FromArgb(124, 58, 237);

        // Position of the white marker (0 = left, 1 = right)
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]

        // Position of the white marker (0 = left, 1 = right)
        public float MarkerPosition
        {
            get { return markerPosition; }
            set { markerPosition = Math.Max(0f, Math.Min(1f, value)); Invalidate(); }
        }

        public GradientBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);

            BackColor = Color.Transparent;
            Size = new Size(300, 22);
            Cursor = Cursors.Hand;
        }

        // Returns the color at a position between 0 and 1
        public Color GetColorAt(float position)
        {
            float scaled = position * (colors.Length - 1);
            int index = (int)Math.Floor(scaled);
            if (index >= colors.Length - 1) return colors[colors.Length - 1];
            if (index < 0) return colors[0];

            float t = scaled - index;
            Color a = colors[index];
            Color b = colors[index + 1];
            return Color.FromArgb(
                (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t),
                (int)(a.B + (b.B - a.B) * t));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            MarkerPosition = (float)e.X / Width;
            PickedColor = GetColorAt(markerPosition);
            ColorPicked?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int barHeight = Height - 8;
            Rectangle bar = new Rectangle(Height / 2, 4, Width - Height, barHeight);
            if (bar.Width <= 0 || bar.Height <= 0) return;

            using (LinearGradientBrush brush = new LinearGradientBrush(bar, colors[0], colors[colors.Length - 1], 0f))
            using (GraphicsPath path = RoundedPanel.GetRoundedRectPath(bar, barHeight / 2))
            {
                ColorBlend blend = new ColorBlend();
                blend.Colors = colors;
                blend.Positions = new float[] { 0f, 1f / 6, 2f / 6, 3f / 6, 4f / 6, 5f / 6, 1f };
                brush.InterpolationColors = blend;
                g.FillPath(brush, path);
            }

            // White marker circle
            int x = bar.Left + (int)(bar.Width * markerPosition);
            int size = Height - 2;
            using (SolidBrush fill = new SolidBrush(GetColorAt(markerPosition)))
            using (Pen ring = new Pen(Color.White, 2.5f))
            {
                g.FillEllipse(fill, x - size / 2, 1, size - 1, size - 1);
                g.DrawEllipse(ring, x - size / 2, 1, size - 1, size - 1);
            }
        }
    }
}
```

### `Controls/ColorSwatchButton.cs`

```csharp
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.ComponentModel;

namespace WinFormsApp2.Controls
{
    // A small round color button used in the Color Control section.
    // When Selected is true a white ring is drawn around it.
    public class ColorSwatchButton : Control
    {
        private Color swatchColor = Color.FromArgb(124, 58, 237);
        private bool selected = false;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public Color SwatchColor
        {
            get { return swatchColor; }
            set { swatchColor = value; Invalidate(); }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public bool Selected
        {
            get { return selected; }
            set { selected = value; Invalidate(); }
        }

        public ColorSwatchButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);

            BackColor = Color.Transparent;
            Size = new Size(32, 32);
            Cursor = Cursors.Hand;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            // Always draw a perfect circle, even if the control is not square
            int size = Math.Min(Width, Height) - 1;
            int x = (Width - size) / 2;
            int y = (Height - size) / 2;

            if (selected)
            {
                using (Pen ring = new Pen(Color.FromArgb(248, 250, 252), 2f))
                {
                    g.DrawEllipse(ring, x + 1, y + 1, size - 2, size - 2);
                }
                using (SolidBrush brush = new SolidBrush(swatchColor))
                {
                    g.FillEllipse(brush, x + 5, y + 5, size - 10, size - 10);
                }
            }
            else
            {
                using (SolidBrush brush = new SolidBrush(swatchColor))
                {
                    g.FillEllipse(brush, x + 3, y + 3, size - 6, size - 6);
                }
            }
        }
    }
}
```

### `Controls/CircularGauge.cs`

```csharp
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.ComponentModel;

namespace WinFormsApp2.Controls
{
    // Circular brightness indicator used in the System Overview card.
    // It can be dragged from the Toolbox and edited in the Properties window.
    public class CircularGauge : Control
    {
        private int value = 54;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public int Value
        {
            get { return value; }
            set
            {
                this.value = Math.Max(0, Math.Min(100, value));
                Invalidate();
            }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public Color TrackColor { get; set; } = Color.FromArgb(37, 28, 73);
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public Color ProgressColor { get; set; } = Color.FromArgb(124, 58, 237);
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public int Thickness { get; set; } = 10;

        public CircularGauge()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);

            BackColor = Color.Transparent;
            ForeColor = Color.FromArgb(248, 250, 252);
            Size = new Size(110, 110);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int margin = Thickness / 2 + 2;
            Rectangle rect = new Rectangle(margin, margin, Width - margin * 2 - 1, Height - margin * 2 - 1);
            if (rect.Width <= 0 || rect.Height <= 0) return;

            // Background ring
            using (Pen trackPen = new Pen(TrackColor, Thickness))
            {
                g.DrawEllipse(trackPen, rect);
            }

            // Progress ring (starts at the top)
            float sweep = value / 100f * 360f;
            if (sweep > 0)
            {
                using (Pen progressPen = new Pen(ProgressColor, Thickness))
                {
                    progressPen.StartCap = LineCap.Round;
                    progressPen.EndCap = LineCap.Round;
                    g.DrawArc(progressPen, rect, -90, sweep);
                }
            }

            // Light bulb icon + percentage in the middle
            using (Font iconFont = new Font("Segoe MDL2 Assets", 13f))
            using (Font textFont = new Font("Segoe UI", 13f, FontStyle.Bold))
            using (SolidBrush iconBrush = new SolidBrush(Color.FromArgb(192, 132, 252)))
            using (SolidBrush textBrush = new SolidBrush(ForeColor))
            using (StringFormat center = new StringFormat())
            {
                center.Alignment = StringAlignment.Center;
                center.LineAlignment = StringAlignment.Center;
                g.DrawString("\uEA80", iconFont, iconBrush, new RectangleF(0, Height / 2f - 30, Width, 26), center);
                g.DrawString(value + "%", textFont, textBrush, new RectangleF(0, Height / 2f - 4, Width, 28), center);
            }
        }
    }
}
```

### `Controls/ModernSlider.cs`

```csharp
using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace WinFormsApp2.Controls
{
    /// <summary>
    /// Modern GDI+ slider control with a dynamic progress fill track,
    /// smooth rounded thumb, hover feedback, and drag interaction.
    /// Drop-in compatible with System.Windows.Forms.TrackBar.
    /// </summary>
    public class ModernSlider : Control, ISupportInitialize
    {
        private int value = 50;
        private int minimum = 0;
        private int maximum = 100;
        private bool isDragging = false;
        private bool isHovered = false;

        private Color trackColor = Color.FromArgb(40, 32, 78);
        private Color fillColor = Color.FromArgb(59, 130, 246);
        private Color thumbColor = Color.FromArgb(59, 130, 246);
        private Color thumbHoverColor = Color.FromArgb(96, 165, 250);

        private int trackHeight = 6;
        private int thumbSize = 16;

        public event EventHandler? Scroll;
        public event EventHandler? ValueChanged;

        public ModernSlider()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor |
                     ControlStyles.Selectable, true);

            BackColor = Color.FromArgb(27, 21, 56);
            Cursor = Cursors.Hand;
            Size = new Size(281, 40);
        }

        public void BeginInit() { }
        public void EndInit() { }

        [Category("Behavior")]
        [DefaultValue(50)]
        public int Value
        {
            get => value;
            set
            {
                int clamped = Math.Max(minimum, Math.Min(maximum, value));
                if (this.value == clamped) return;
                this.value = clamped;
                Invalidate();
                ValueChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        [Category("Behavior")]
        [DefaultValue(0)]
        public int Minimum
        {
            get => minimum;
            set
            {
                minimum = value;
                if (this.value < minimum) Value = minimum;
                Invalidate();
            }
        }

        [Category("Behavior")]
        [DefaultValue(100)]
        public int Maximum
        {
            get => maximum;
            set
            {
                maximum = Math.Max(minimum + 1, value);
                if (this.value > maximum) Value = maximum;
                Invalidate();
            }
        }

        [Category("Appearance")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color TrackColor
        {
            get => trackColor;
            set { trackColor = value; Invalidate(); }
        }

        [Category("Appearance")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color FillColor
        {
            get => fillColor;
            set { fillColor = value; Invalidate(); }
        }

        [Category("Appearance")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color ThumbColor
        {
            get => thumbColor;
            set { thumbColor = value; Invalidate(); }
        }

        [Category("Appearance")]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color ThumbHoverColor
        {
            get => thumbHoverColor;
            set { thumbHoverColor = value; Invalidate(); }
        }

        // Dummy properties for WinForms TrackBar designer compatibility
        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int TickFrequency { get; set; } = 10;

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public TickStyle TickStyle { get; set; } = TickStyle.None;

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public override bool AutoSize
        {
            get => base.AutoSize;
            set => base.AutoSize = value;
        }

        private Rectangle GetTrackBounds()
        {
            int padding = thumbSize / 2 + 2;
            int trackW = Math.Max(1, Width - padding * 2);
            int trackY = (Height - trackHeight) / 2;
            return new Rectangle(padding, trackY, trackW, trackHeight);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            // Clear background
            using (SolidBrush bgBrush = new SolidBrush(BackColor))
            {
                g.FillRectangle(bgBrush, ClientRectangle);
            }

            Rectangle trackRect = GetTrackBounds();
            if (trackRect.Width <= 0) return;

            // 1. Draw base unfilled track
            using (GraphicsPath trackPath = RoundedPanel.GetRoundedRectPath(trackRect, trackHeight / 2))
            using (SolidBrush trackBrush = new SolidBrush(trackColor))
            {
                g.FillPath(trackBrush, trackPath);
            }

            // 2. Draw dynamic filled track (progress line that grows/shrinks)
            float range = maximum - minimum;
            float ratio = range > 0 ? (float)(value - minimum) / range : 0f;
            ratio = Math.Max(0f, Math.Min(1f, ratio));

            int fillWidth = (int)Math.Round(ratio * trackRect.Width);
            if (fillWidth > 0)
            {
                Rectangle fillRect = new Rectangle(trackRect.X, trackRect.Y, fillWidth, trackHeight);
                using (GraphicsPath fillPath = RoundedPanel.GetRoundedRectPath(fillRect, trackHeight / 2))
                using (SolidBrush fillBrush = new SolidBrush(fillColor))
                {
                    g.FillPath(fillBrush, fillPath);
                }
            }

            // 3. Draw Thumb (the interactive "blue circle")
            int thumbX = trackRect.X + fillWidth;
            int thumbY = Height / 2;
            Rectangle thumbRect = new Rectangle(thumbX - thumbSize / 2, thumbY - thumbSize / 2, thumbSize, thumbSize);

            // Subtle glow around thumb when hovering or dragging
            if (isHovered || isDragging)
            {
                using (SolidBrush glowBrush = new SolidBrush(Color.FromArgb(50, thumbColor)))
                {
                    g.FillEllipse(glowBrush, thumbRect.X - 4, thumbRect.Y - 4, thumbSize + 8, thumbSize + 8);
                }
            }

            // Thumb body
            using (SolidBrush thumbBrush = new SolidBrush((isHovered || isDragging) ? thumbHoverColor : thumbColor))
            {
                g.FillEllipse(thumbBrush, thumbRect);
            }

            // Crisp inner border / highlight on thumb
            using (Pen borderPen = new Pen(Color.FromArgb(220, 255, 255, 255), 1.5f))
            {
                g.DrawEllipse(borderPen, thumbRect);
            }
        }

        private void UpdateValueFromMouse(int mouseX)
        {
            Rectangle trackRect = GetTrackBounds();
            if (trackRect.Width <= 0) return;

            float ratio = (float)(mouseX - trackRect.X) / trackRect.Width;
            ratio = Math.Max(0f, Math.Min(1f, ratio));
            int newValue = minimum + (int)Math.Round(ratio * (maximum - minimum));

            if (newValue != value)
            {
                Value = newValue;
                Scroll?.Invoke(this, EventArgs.Empty);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                isDragging = true;
                Capture = true;
                UpdateValueFromMouse(e.X);
                Focus();
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (isDragging)
            {
                UpdateValueFromMouse(e.X);
            }
            else
            {
                // Check if hovering thumb or track
                Rectangle trackRect = GetTrackBounds();
                float ratio = (maximum - minimum) > 0 ? (float)(value - minimum) / (maximum - minimum) : 0f;
                int thumbX = trackRect.X + (int)Math.Round(ratio * trackRect.Width);
                int thumbY = Height / 2;
                Rectangle thumbRect = new Rectangle(thumbX - thumbSize / 2, thumbY - thumbSize / 2, thumbSize, thumbSize);
                bool hoveredNow = thumbRect.Contains(e.Location) || trackRect.Contains(e.Location);
                if (hoveredNow != isHovered)
                {
                    isHovered = hoveredNow;
                    Invalidate();
                }
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (isDragging)
            {
                isDragging = false;
                Capture = false;
                Invalidate();
            }
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            isHovered = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            isHovered = false;
            Invalidate();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Down)
            {
                Value = Math.Max(minimum, value - 1);
                Scroll?.Invoke(this, EventArgs.Empty);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Right || e.KeyCode == Keys.Up)
            {
                Value = Math.Min(maximum, value + 1);
                Scroll?.Invoke(this, EventArgs.Empty);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Home)
            {
                Value = minimum;
                Scroll?.Invoke(this, EventArgs.Empty);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.End)
            {
                Value = maximum;
                Scroll?.Invoke(this, EventArgs.Empty);
                e.Handled = true;
            }
        }
    }
}
```

### `Controls/RoundedPanel.cs`

```csharp
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace WinFormsApp2.Controls
{
    // A panel with rounded corners and a border, used for all the cards.
    // Drag it from the Toolbox like a normal Panel and change FillColor, BorderColor and BorderRadius.
    public class RoundedPanel : Panel
    {
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public int BorderRadius { get; set; } = RoundedUIHelper.CardRadius;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public Color BorderColor { get; set; } = Color.FromArgb(56, 43, 99);

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public float BorderThickness { get; set; } = 1f;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public Color FillColor { get; set; } = Color.FromArgb(27, 21, 56);

        public RoundedPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);

            BackColor = Color.Transparent;
            Padding = new Padding(12);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            if (rect.Width <= 0 || rect.Height <= 0) return;

            using (GraphicsPath path = RoundedUIHelper.CreatePath(rect, RoundedUIHelper.ScaleRadius(this, BorderRadius)))
            {
                // Background fill
                using (SolidBrush brush = new SolidBrush(FillColor))
                {
                    g.FillPath(brush, path);
                }

                // Border outline
                if (BorderThickness > 0)
                {
                    using (Pen pen = new Pen(BorderColor, BorderThickness))
                    {
                        g.DrawPath(pen, path);
                    }
                }
            }
        }

        public static GraphicsPath GetRoundedRectPath(Rectangle rect, int radius) =>
            RoundedUIHelper.CreatePath(rect, radius);
    }
}
```

### `Controls/SimpleProgressBar.cs`

```csharp
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.ComponentModel;

namespace WinFormsApp2.Controls
{
    // A flat, rounded progress bar. The standard ProgressBar is always green
    // on Windows, so this one lets us use the purple theme color.
    public class SimpleProgressBar : Control
    {
        private int value = 50;
        private int maximum = 100;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public int Value
        {
            get { return value; }
            set { this.value = Math.Max(0, Math.Min(maximum, value)); Invalidate(); }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public int Maximum
        {
            get { return maximum; }
            set { maximum = Math.Max(1, value); Invalidate(); }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public Color BarColor { get; set; } = Color.FromArgb(124, 58, 237);
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public Color TrackColor { get; set; } = Color.FromArgb(40, 32, 78);

        public SimpleProgressBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);

            BackColor = Color.Transparent;
            Size = new Size(200, 8);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle track = new Rectangle(0, 0, Width - 1, Height - 1);
            if (track.Width <= 0 || track.Height <= 0) return;

            using (GraphicsPath path = RoundedPanel.GetRoundedRectPath(track, Height / 2))
            using (SolidBrush brush = new SolidBrush(TrackColor))
            {
                g.FillPath(brush, path);
            }

            int fillWidth = (int)(track.Width * (value / (float)maximum));
            if (fillWidth >= Height)
            {
                Rectangle fill = new Rectangle(0, 0, fillWidth, Height - 1);
                using (GraphicsPath path = RoundedPanel.GetRoundedRectPath(fill, Height / 2))
                using (SolidBrush brush = new SolidBrush(BarColor))
                {
                    g.FillPath(brush, path);
                }
            }
        }
    }
}
```

### `Controls/RoundedUIHelper.cs`

```csharp
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace WinFormsApp2.Controls
{
    public static class RoundedUIHelper
    {
        public const int CardRadius = 16;
        public const int ButtonRadius = 8;
        public const int InputRadius = 8;
        public const int PopupRadius = CardRadius;

        private static readonly ConditionalWeakTable<Control, CornerStyle> styles = new();
        private static readonly ConditionalWeakTable<Control, object> watched = new();
        private static readonly ConditionalWeakTable<Panel, object> customPanels = new();
        private static readonly ConditionalWeakTable<Control, object> exclusions = new();

        public static GraphicsPath CreatePath(RectangleF bounds, float radius)
        {
            var path = new GraphicsPath();
            if (bounds.Width <= 0 || bounds.Height <= 0)
                return path;

            float diameter = Math.Min(Math.Max(0, 2 * radius), Math.Min(bounds.Width, bounds.Height));
            if (diameter == 0)
            {
                path.AddRectangle(bounds);
                return path;
            }

            path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }

        internal static float ScaleRadius(Control control, int radius) => radius * control.DeviceDpi / 96f;

        internal static void ApplyToForm(Form form, bool popup = false)
        {
            if (LicenseManager.UsageMode != LicenseUsageMode.Designtime)
                form.Load += (_, _) => Watch(form, popup);
        }

        private static void Watch(Control control, bool popup)
        {
            if (control.Site?.DesignMode == true || watched.TryGetValue(control, out _))
                return;

            watched.Add(control, new object());
            // Composite WinForms controls own the layout of their embedded editors.
            if (control is UpDownBase or DateTimePicker or DataGridView or ToolStrip)
                return;
            control.ControlAdded += (_, e) =>
            {
                if (e.Control is { } child)
                    Watch(child, popup);
            };
            foreach (Control child in control.Controls.Cast<Control>().ToArray())
                Watch(child, popup);

            int radius = popup && control.Parent is Form ? PopupRadius : CardRadius;
            switch (control)
            {
                case RoundedPanel rounded:
                    rounded.BorderRadius = radius;
                    break;
                case Panel panel when IsCard(panel):
                    Apply(panel, radius);
                    break;
                case Button button when button.GetType() == typeof(Button) &&
                    button.FlatStyle is FlatStyle.Flat or FlatStyle.Standard &&
                    button.Image is null && button.ImageList is null && button.BackgroundImage is null &&
                    button.Text.Any(char.IsLetterOrDigit):
                    Apply(button, ButtonRadius);
                    break;
            }
        }

        private static bool IsCard(Panel panel) =>
            panel.GetType() == typeof(Panel) && !panel.AutoScroll &&
            !customPanels.TryGetValue(panel, out _) &&
            panel.Dock != DockStyle.Fill &&
            !panel.Name.Contains("Chart", StringComparison.OrdinalIgnoreCase) &&
            !panel.Name.EndsWith("Host", StringComparison.OrdinalIgnoreCase) &&
            (panel.BackgroundImage != null || panel.BorderStyle != BorderStyle.None ||
             (panel.BackColor.A == 255 && panel.BackColor != panel.Parent?.BackColor));

        internal static void UseCustomPanelPainting(Panel panel) =>
            customPanels.GetValue(panel, _ => new object());

        internal static void Exclude(Control control) => exclusions.GetValue(control, _ => new object());

        internal static void Apply(Control control, int radius, bool clip = true)
        {
            if (LicenseManager.UsageMode == LicenseUsageMode.Designtime || exclusions.TryGetValue(control, out _))
                return;
            var style = styles.GetValue(control, target => new CornerStyle(target));
            style.Update(radius, clip);
        }

        internal static int ScalePixels(Control control, int pixels) => (int)Math.Round(ScaleRadius(control, pixels));

        private sealed class CornerStyle
        {
            private readonly Control control;
            private readonly NativeSurfacePaint? nativePaint;
            private GraphicsPath? corners;
            private Rectangle[] cornerContent = [];
            private int radius;
            private bool clip;

            internal CornerStyle(Control control)
            {
                this.control = control;
                if (control is Button button)
                {
                    int borderWidth = button.FlatAppearance.BorderSize;
                    nativePaint = new NativeSurfacePaint(button,
                        graphics => PaintButtonBorder(button, borderWidth, graphics));
                }
                else if (control is Panel)
                    nativePaint = new NativeSurfacePaint(control, PaintCorners);
                else
                    control.Paint += (_, e) => PaintCorners(e.Graphics);

                control.SizeChanged += (_, _) => Rebuild();
                control.DpiChangedAfterParent += (_, _) => Rebuild();
                if (control is Panel)
                    control.Layout += (_, _) =>
                    {
                        if (clip && !cornerContent.SequenceEqual(GetCornerContent()))
                            Rebuild();
                    };
                control.Disposed += (_, _) =>
                {
                    nativePaint?.Detach();
                    corners?.Dispose();
                };
            }

            internal void Update(int newRadius, bool newClip)
            {
                if (radius == newRadius && clip == newClip)
                    return;
                if (clip && !newClip)
                    control.Region = null;
                radius = newRadius;
                clip = newClip;
                Rebuild();
            }

            private void Rebuild()
            {
                corners?.Dispose();
                corners = null;
                var bounds = new RectangleF(0, 0, control.Width, control.Height);
                if (bounds.Width > 0 && bounds.Height > 0)
                {
                    float scaled = ScaleRadius(control, radius);
                    corners = CreatePath(bounds, scaled);
                    // Fill the area between the original window and the rounded outline.
                    corners.AddRectangle(RectangleF.Inflate(bounds, 2, 2));
                    if (clip)
                    {
                        // Leave a narrow edge for antialiasing inside the native window region.
                        using var clipPath = CreatePath(bounds, control is Button ? scaled : Math.Max(0, scaled - 2));
                        var region = new Region(clipPath);
                        cornerContent = control is Panel ? GetCornerContent() : [];
                        foreach (Rectangle childBounds in cornerContent)
                            region.Union(childBounds);
                        control.Region = region;
                    }
                }
                else if (clip)
                {
                    control.Region = null;
                }
                control.Invalidate();
            }

            private Rectangle[] GetCornerContent()
            {
                float inset = Math.Min(ScaleRadius(control, radius), Math.Min(control.Width, control.Height) / 2f);
                return control.Controls.Cast<Control>().Select(child => child.Bounds)
                    .Where(bounds =>
                        (bounds.Left < inset || bounds.Right > control.Width - inset) &&
                        (bounds.Top < inset || bounds.Bottom > control.Height - inset))
                    .ToArray();
            }

            private void PaintCorners(Graphics graphics)
            {
                if (corners is null || control.Parent is not { } parent)
                    return;

                Color background = parent is RoundedPanel rounded ? rounded.FillColor : parent.BackColor;
                while (background.A < 255 && parent.Parent is { } ancestor)
                {
                    parent = ancestor;
                    background = parent is RoundedPanel surface ? surface.FillColor : parent.BackColor;
                }

                var state = graphics.Save();
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var brush = new SolidBrush(background);
                graphics.FillPath(brush, corners);
                graphics.Restore(state);
            }

            private void PaintButtonBorder(Button button, int borderWidth, Graphics graphics)
            {
                if (button.Width < 3 || button.Height < 3)
                    return;
                Color border = button.FlatAppearance.BorderColor;
                if (border.IsEmpty)
                {
                    int opacity = borderWidth == 0 ? 100 : 220;
                    border = Color.FromArgb(opacity, button.ForeColor);
                }
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var path = CreatePath(new RectangleF(.7f, .7f, button.Width - 1.4f, button.Height - 1.4f),
                    Math.Max(0, ScaleRadius(button, radius) - 1));
                using var pen = new Pen(border, Math.Max(1, ScalePixels(button, borderWidth)));
                graphics.DrawPath(pen, path);
            }
        }

        // Keep the native window responsible for its normal painting and input messages.
        private sealed class NativeSurfacePaint : NativeWindow
        {
            private const int PaintMessage = 0x000F;
            private const int NonClientPaintMessage = 0x0085;
            private const uint WindowDc = 0x00000001;
            private const uint CachedDc = 0x00000002;
            private const uint ClipChildren = 0x00000008;
            private readonly Action<Graphics> paint;

            internal NativeSurfacePaint(Control control, Action<Graphics> paint)
            {
                this.paint = paint;
                control.HandleCreated += (_, _) => AssignHandle(control.Handle);
                control.HandleDestroyed += (_, _) => Detach();
                if (control.IsHandleCreated)
                    AssignHandle(control.Handle);
            }

            internal void Detach()
            {
                if (Handle != IntPtr.Zero)
                    ReleaseHandle();
            }

            protected override void WndProc(ref Message message)
            {
                base.WndProc(ref message);
                if (message.Msg is not (PaintMessage or NonClientPaintMessage) || Handle == IntPtr.Zero)
                    return;

                IntPtr window = Handle;
                IntPtr dc = GetDCEx(window, IntPtr.Zero, WindowDc | CachedDc | ClipChildren);
                if (dc == IntPtr.Zero)
                    return;
                try
                {
                    using var graphics = Graphics.FromHdc(dc);
                    paint(graphics);
                }
                finally
                {
                    ReleaseDC(window, dc);
                }
            }

            [DllImport("user32.dll", ExactSpelling = true)]
            private static extern IntPtr GetDCEx(IntPtr window, IntPtr clipRegion, uint flags);

            [DllImport("user32.dll", ExactSpelling = true)]
            private static extern int ReleaseDC(IntPtr window, IntPtr dc);
        }
    }
}
```

### `Controls/RoundedInputFrame.cs`

```csharp
using System.Drawing.Drawing2D;

namespace WinFormsApp2.Controls;

internal sealed class RoundedInputFrame : Control
{
    private readonly Control input;
    private bool arranging;

    internal RoundedInputFrame(Control input)
    {
        this.input = input;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
            ControlStyles.SupportsTransparentBackColor, true);
        SetStyle(ControlStyles.Selectable, false);
        BackColor = Color.Transparent;
        TabStop = false;
        input.Enter += (_, _) => Invalidate();
        input.Leave += (_, _) => Invalidate();
        input.BackColorChanged += (_, _) => Invalidate();
        input.VisibleChanged += (_, _) => Invalidate();
        input.FontChanged += (_, _) => ArrangeInput();
        DpiChangedAfterParent += (_, _) => ArrangeInput();
        input.Dock = DockStyle.None;
        input.Anchor = AnchorStyles.Top | AnchorStyles.Left;
        input.TabIndex = 0;
        if (input is TextBoxBase text)
            text.BorderStyle = BorderStyle.None;
        Controls.Add(input);
        ArrangeInput();
    }

    internal static void Wrap(Control input, int height)
    {
        if (input.Parent is not { } parent || parent is RoundedInputFrame)
            return;

        Rectangle old = input.Bounds;
        int index = parent.Controls.GetChildIndex(input);
        var anchor = input.Anchor;
        var tabIndex = input.TabIndex;

        parent.SuspendLayout();
        try
        {
            var frame = new RoundedInputFrame(input)
            {
                Bounds = new Rectangle(old.Location, new Size(old.Width, height)),
                Anchor = anchor,
                TabIndex = tabIndex
            };
            parent.Controls.Add(frame);
            parent.Controls.SetChildIndex(frame, index);
        }
        finally
        {
            parent.ResumeLayout(true);
        }
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        ArrangeInput();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Width < 2 || Height < 2 || !input.Visible)
            return;

        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = RoundedUIHelper.CreatePath(new RectangleF(.5f, .5f, Width - 1, Height - 1),
            RoundedUIHelper.ScaleRadius(this, RoundedUIHelper.InputRadius));
        using var fill = new SolidBrush(input.BackColor);
        using var outline = new Pen(Color.FromArgb(input.Focused ? 170 : 85, input.ForeColor));
        e.Graphics.FillPath(fill, path);
        e.Graphics.DrawPath(outline, path);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left && input.Visible)
            input.Focus();
    }

    private void ArrangeInput()
    {
        if (arranging || input.Parent != this)
            return;

        arranging = true;
        try
        {
            int nativeHeight = input switch
            {
                TextBoxBase { Multiline: true } => Math.Max(1, Height - RoundedUIHelper.ScalePixels(this, 12)),
                TextBoxBase text => text.PreferredHeight,
                ComboBox combo => combo.PreferredHeight,
                _ => input.Height
            };
            int inset = Math.Min(RoundedUIHelper.ScalePixels(this, 12), Math.Max(0, (Width - 24) / 2));
            input.SetBounds(inset, Math.Max(0, (Height - nativeHeight) / 2),
                Math.Max(1, Width - inset * 2), nativeHeight);
        }
        finally
        {
            arranging = false;
        }
    }

}
```

### `classes/AppColors.cs`

```csharp
using System.Drawing;

namespace WinFormsApp2.classes
{
    // The color palette of the SmartHome design.
    // (The Designer files use the same values directly.)
    public static class AppColors
    {
        public static readonly Color MainBackground = ColorTranslator.FromHtml("#090817");
        public static readonly Color SecondaryBackground = ColorTranslator.FromHtml("#15112E");
        public static readonly Color CardBackground = ColorTranslator.FromHtml("#1B1538");
        public static readonly Color NavigationBackground = ColorTranslator.FromHtml("#100D26");
        public static readonly Color PrimaryPurple = ColorTranslator.FromHtml("#7C3AED");
        public static readonly Color AccentPurple = ColorTranslator.FromHtml("#A855F7");
        public static readonly Color NeonViolet = ColorTranslator.FromHtml("#C084FC");
        public static readonly Color PrimaryText = ColorTranslator.FromHtml("#F8FAFC");
        public static readonly Color SecondaryText = ColorTranslator.FromHtml("#A5A1C2");
        public static readonly Color OnlineGreen = ColorTranslator.FromHtml("#22E6A8");
        public static readonly Color Border = ColorTranslator.FromHtml("#382B63");
        public static readonly Color HoverBackground = ColorTranslator.FromHtml("#221B45");
        public static readonly Color DangerRed = ColorTranslator.FromHtml("#F43F5E");
        public static readonly Color FavoriteYellow = ColorTranslator.FromHtml("#FACC15");
    }
}
```

### `classes/AppData.cs`

```csharp
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text.Json;

namespace WinFormsApp2.classes
{
    // Simple class that stores the lighting information of one room
    public class RoomData
    {
        public string Name { get; set; }
        public string Subtitle { get; set; }
        public int Brightness { get; set; }
        public bool IsOn { get; set; }
        public bool IsFavorite { get; set; }
        public Color LightColor { get; set; } = AppColors.PrimaryPurple;
        public bool AutoOffEnabled { get; set; }
        public int AutoOffMinutes { get; set; } = 30;

        public RoomData(string name, string subtitle, int brightness, bool isOn, bool isFavorite)
        {
            Name = name;
            Subtitle = subtitle;
            Brightness = brightness;
            IsOn = isOn;
            IsFavorite = isFavorite;
        }

        public void TurnOn()
        {
            IsOn = true;
            if (Brightness <= 0)
            {
                Brightness = AppData.Settings.DefaultBrightness;
            }
        }

        public void TurnOff()
        {
            IsOn = false;
            Brightness = 0;
        }

        public void SetBrightness(int value)
        {
            if (value < 0) value = 0;
            if (value > 100) value = 100;

            Brightness = value;
            IsOn = Brightness > 0;
        }

        // Simple energy formula: every room has a 60 W lamp
        public double GetWatts()
        {
            if (!IsOn) return 0;
            return 60.0 * Brightness / 100.0;
        }
    }

    // Settings that are saved to settings.json
    public class AppSettings
    {
        public int DefaultBrightness { get; set; } = 75;
        public bool NotificationsEnabled { get; set; } = true;
        public bool AutoOffEnabled { get; set; } = false;
        public string Theme { get; set; } = "Dark Purple";
    }

    // All the data of the application in one simple static class
    public static class AppData
    {
        // Raised every time something changes, so the pages can refresh
        public static event Action DataChanged;

        public static List<RoomData> Rooms { get; } = new List<RoomData>
        {
            new RoomData("Living Room", "Relax & Enjoy", 75, true, true),
            new RoomData("Bedroom", "Sleep in Comfort", 60, true, true),
            new RoomData("Kitchen", "Cook with Clarity", 80, true, true),
            new RoomData("Bathroom", "Fresh & Bright", 0, false, false)
        };

        public static AppSettings Settings { get; set; } = new AppSettings();

        public static bool SecurityArmed { get; set; } = true;
        public static bool EnergySavingMode { get; set; } = false;

        public static void NotifyDataChanged()
        {
            DataChanged?.Invoke();
        }

        // ----- Quick actions -----

        public static void AllLightsOn()
        {
            foreach (RoomData room in Rooms)
            {
                room.TurnOn();
            }
            NotifyDataChanged();
        }

        public static void AllLightsOff()
        {
            foreach (RoomData room in Rooms)
            {
                room.TurnOff();
            }
            NotifyDataChanged();
        }

        public static void NightMode()
        {
            foreach (RoomData room in Rooms)
            {
                room.IsOn = true;
                room.Brightness = 20;
            }
            NotifyDataChanged();
        }

        public static void RelaxMode()
        {
            int[] values = { 40, 30, 40, 20 };
            for (int i = 0; i < Rooms.Count; i++)
            {
                Rooms[i].IsOn = true;
                Rooms[i].Brightness = values[i];
            }
            NotifyDataChanged();
        }

        public static void SetColorForAllRooms(Color color)
        {
            foreach (RoomData room in Rooms)
            {
                room.LightColor = color;
            }
            NotifyDataChanged();
        }

        // Energy saving mode limits every room that is on to 30 %
        public static void ApplyEnergySaving()
        {
            foreach (RoomData room in Rooms)
            {
                if (room.IsOn && room.Brightness > 30)
                {
                    room.Brightness = 30;
                }
            }
            NotifyDataChanged();
        }

        // ----- Calculations -----

        public static int GetAverageBrightness()
        {
            int sum = 0;
            foreach (RoomData room in Rooms)
            {
                sum += room.Brightness;
            }
            return (int)Math.Round((double)sum / Rooms.Count);
        }

        public static int GetOnRoomsCount()
        {
            int count = 0;
            foreach (RoomData room in Rooms)
            {
                if (room.IsOn) count++;
            }
            return count;
        }

        public static int GetOffRoomsCount()
        {
            return Rooms.Count - GetOnRoomsCount();
        }

        public static double GetTotalWatts()
        {
            double total = 0;
            foreach (RoomData room in Rooms)
            {
                total += room.GetWatts();
            }
            return total;
        }

        // ----- Save / load settings (JSON file next to the .exe) -----

        private static string SettingsFilePath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.json"); }
        }

        public static void SaveSettings()
        {
            try
            {
                string json = JsonSerializer.Serialize(Settings, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(SettingsFilePath, json);
            }
            catch (Exception)
            {
                // Saving settings is not critical for this project
            }
        }

        public static void LoadSettings()
        {
            try
            {
                if (File.Exists(SettingsFilePath))
                {
                    AppSettings loaded = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(SettingsFilePath));
                    if (loaded != null)
                    {
                        Settings = loaded;
                    }
                }
            }
            catch (Exception)
            {
                Settings = new AppSettings();
            }
        }
    }
}
```

### `classes/DatabaseConnection.cs`

```csharp
using Microsoft.Data.SqlClient;

namespace WinFormsApp2.classes
{
    public static class DatabaseConnection
    {
        private static readonly string connectionString =
            @"Server=(localdb)\MSSQLLocalDB;
              Database=SmartHomeDB;
              Integrated Security=True;
              Encrypt=False;";

        public static SqlConnection GetConnection()
        {
            return new SqlConnection(connectionString);
        }

        public static bool TestConnection()
        {
            using (SqlConnection connection = GetConnection())
            {
                connection.Open();
                return true;
            }
        }
    }
}
```

### `classes/DatabaseHelper.cs`

```csharp
using System.Data;
using Microsoft.Data.SqlClient;

namespace WinFormsApp2.classes
{
    public static class DatabaseHelper
    {
        // SELECT
        public static DataTable ExecuteQuery(
            string query,
            params SqlParameter[] parameters)
        {
            using var connection =
                DatabaseConnection.GetConnection();

            using var command =
                new SqlCommand(query, connection);

            command.Parameters.AddRange(parameters);

            using var adapter =
                new SqlDataAdapter(command);

            DataTable table = new DataTable();

            connection.Open();
            adapter.Fill(table);

            return table;
        }

        // INSERT, UPDATE, DELETE
        public static int ExecuteNonQuery(
            string query,
            params SqlParameter[] parameters)
        {
            using var connection =
                DatabaseConnection.GetConnection();

            using var command =
                new SqlCommand(query, connection);

            command.Parameters.AddRange(parameters);

            connection.Open();

            return command.ExecuteNonQuery();
        }

        // COUNT, SUM, AVG, Single Value
        public static object? ExecuteScalar(
            string query,
            params SqlParameter[] parameters)
        {
            using var connection =
                DatabaseConnection.GetConnection();

            using var command =
                new SqlCommand(query, connection);

            command.Parameters.AddRange(parameters);

            connection.Open();

            return command.ExecuteScalar();
        }
    }
}
```

### `classes/UserSession.cs`

```csharp
namespace WinFormsApp2.classes
{
    public static class UserSession
    {
        public static int UserID { get; private set; }

        public static string FullName { get; private set; }
            = string.Empty;

        public static string Email { get; private set; }
            = string.Empty;

        public static bool IsLoggedIn => UserID > 0;

        public static void Login(
            int userID,
            string fullName,
            string email)
        {
            UserID = userID;
            FullName = fullName;
            Email = email;
        }

        public static void Logout()
        {
            UserID = 0;
            FullName = string.Empty;
            Email = string.Empty;
        }
    }
}
```

### `Forms/main.cs`

```csharp

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using WinFormsApp2.Popups;
using WinFormsApp2.UserControls;
using static System.Windows.Forms.DataFormats;
using WinFormsApp2.classes;

namespace WinFormsApp2
{
    public partial class main : Form
    {
        // ==========================================
        // SECURITY SERVICE
        // ==========================================

        // ==========================================
        // AUTOMATION ENGINE
        // ==========================================

        private AutomationEngine? automationEngine;

        private bool automationEngineDisposed = false;
        private EnergyConsumptionSimulator? energySimulator;
        private Task? energyShutdown;
        private int pendingEnergyRefresh;


        // ==========================================
        // CONSTRUCTOR
        // ==========================================

        public main()
        {
            InitializeComponent();
            ConfigureShellLayout();
            WinFormsApp2.Controls.RoundedUIHelper.ApplyToForm(this);
            Disposed += (_, _) => _ = StopEnergySimulator();

            this.Text =
                "Smart Home - " + UserSession.FullName;

            pnlProfileMenu.Visible = false;

            pnlNotificationsMenu.Visible = false;

            // Hide Login button after successful login
            btnOpenLogin.Visible = !UserSession.IsLoggedIn;

            // Show Logout button when logged in
            btnLogout.Visible = UserSession.IsLoggedIn;

            Smarthome_.net9.dashboard home =
                new Smarthome_.net9.dashboard();

            home.Dock = DockStyle.Fill;

            pnlMainArea.Controls.Add(home);
        }

        private void ConfigureShellLayout()
        {
            WinFormsApp2.Controls.RoundedUIHelper.Exclude(pnlSidebar);
            WinFormsApp2.Controls.RoundedUIHelper.Exclude(pnlHeader);
            WinFormsApp2.Controls.RoundedUIHelper.Exclude(btnNotifications);
            Button[] sidebarButtons = pnlSidebar.Controls.OfType<Button>().ToArray();
            foreach (Button button in sidebarButtons)
                WinFormsApp2.Controls.RoundedUIHelper.Exclude(button);

            // The old content placeholder sits outside the sidebar and would expand its scroll range.
            pnlContent.Hide();
            pnlSidebar.AutoScroll = true;
            btnautomation.AutoSize = false;
            btnNotifications.Text = string.Empty;
            btnNotifications.AccessibleName = "Notifications";
            btnNotifications.BackgroundImage = Properties.Resources.bell_solid;
            btnNotifications.BackgroundImageLayout = ImageLayout.Zoom;

            Button[] navigation = sidebarButtons.Where(button => button != btnOpenLogin).ToArray();
            int navigationInset = btnHome.Left;
            int navigationWidth = btnHome.Width;
            void AlignNavigation()
            {
                int Scale(int pixels) => WinFormsApp2.Controls.RoundedUIHelper.ScalePixels(pnlSidebar, pixels);
                int requiredWidth = Math.Max(navigationWidth, navigation.Max(button =>
                    TextRenderer.MeasureText(button.Text, button.Font).Width) + Scale(8));
                int rightEdge = pnlSidebar.Width - SystemInformation.VerticalScrollBarWidth - Scale(6);
                int left = Math.Min(navigationInset, Math.Max(Scale(12), rightEdge - requiredWidth));
                int width = Math.Min(requiredWidth, rightEdge - left);
                foreach (Button button in navigation)
                    button.SetBounds(left, button.Top, width, btnHome.Height);
            }
            int connectionInset = pnlHeader.ClientSize.Width - lblConnection.Left;
            void AlignHeader()
            {
                int Scale(int pixels) => WinFormsApp2.Controls.RoundedUIHelper.ScalePixels(pnlHeader, pixels);
                int rightInset = Scale(40);
                int gap = Scale(16);
                int center = pnlHeader.ClientSize.Height / 2;
                picProfile.Location = new Point(pnlHeader.ClientSize.Width - rightInset - picProfile.Width,
                    center - picProfile.Height / 2);
                btnNotifications.Location = new Point(picProfile.Left - gap - btnNotifications.Width,
                    center - btnNotifications.Height / 2);
                lblConnection.Left = Math.Min(pnlHeader.ClientSize.Width - connectionInset,
                    btnNotifications.Left - gap - lblConnection.Width);
                lblConnection.Visible = lblConnection.Left >= Math.Max(lblAppName.Right, lblAppSubtitle.Right) + gap;
            }

            pnlHeader.Resize += (_, _) => AlignHeader();
            pnlSidebar.Resize += (_, _) => AlignNavigation();
            Load += (_, _) =>
            {
                AlignNavigation();
                AlignHeader();
            };
            AlignNavigation();
            AlignHeader();
        }


        // ==========================================
        // START AUTOMATION ENGINE
        // ==========================================

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            InitializeNotificationBadge();

            InitializeAutomationEngine();
            if (UserSession.IsLoggedIn && energySimulator is null)
            {
                energySimulator = new EnergyConsumptionSimulator(UserSession.UserID);
                energySimulator.ReadingsRecorded += OnEnergyReadingsRecorded;
                energySimulator.Start();
            }
        }

        private void OnEnergyReadingsRecorded(object? sender, EventArgs e)
        {
            if (!IsHandleCreated || IsDisposed || Disposing ||
                Interlocked.Exchange(ref pendingEnergyRefresh, 1) != 0)
                return;

            try
            {
                BeginInvoke(() =>
                {
                    Interlocked.Exchange(ref pendingEnergyRefresh, 0);
                    if (IsDisposed || Disposing || sender is not EnergyConsumptionSimulator simulator ||
                        !ReferenceEquals(energySimulator, simulator) || UserSession.UserID != simulator.UserId)
                        return;

                    switch (pnlMainArea.Controls.Cast<Control>().FirstOrDefault())
                    {
                        case Smarthome_.net9.dashboard home:
                            home.RefreshSimulatedEnergy();
                            break;
                        case RoomsOverviewControl rooms:
                            rooms.RefreshSimulatedEnergy();
                            break;
                        case SmartHome.Energycontrol energy:
                            energy.RefreshSimulatedEnergy();
                            break;
                    }
                });
            }
            catch (InvalidOperationException)
            {
                // Closing can destroy the handle between the check and BeginInvoke.
                Interlocked.Exchange(ref pendingEnergyRefresh, 0);
            }
        }

        protected override async void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (e.Cancel)
                return;
            if (energyShutdown is not null)
            {
                e.Cancel = e.CloseReason == CloseReason.UserClosing;
                return;
            }
            Task stop = StopEnergySimulator();
            if (stop.IsCompletedSuccessfully || e.CloseReason != CloseReason.UserClosing)
                return;

            e.Cancel = true;
            energyShutdown = stop;
            try
            {
                await stop;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Energy simulator shutdown failed. {ex}");
            }
            finally
            {
                energyShutdown = null;
                if (!IsDisposed)
                    Close();
            }
        }

        private Task StopEnergySimulator()
        {
            if (energySimulator is not { } simulator)
                return Task.CompletedTask;

            energySimulator = null;
            simulator.ReadingsRecorded -= OnEnergyReadingsRecorded;
            return simulator.StopAsync();
        }


        private void InitializeAutomationEngine()
        {
            if (!UserSession.IsLoggedIn)
                return;

            if (automationEngine != null)
                return;

            automationEngine =
                new AutomationEngine();

            automationEngine.AutomationExecuted +=
                AutomationEngine_AutomationExecuted;

            automationEngine.Start();
        }


        // ==========================================
        // AUTOMATION EXECUTED EVENT
        // ==========================================

        private void AutomationEngine_AutomationExecuted(
            object? sender,
            EventArgs e)
        {
            if (IsDisposed || Disposing)
                return;

            System.Diagnostics.Debug.WriteLine(
                "Automation execution completed at " +
                DateTime.Now.ToString("HH:mm:ss")
            );

            // Device states are updated in the database.
            // Pages will load the latest values when reopened.
        }


        // ==========================================
        // STOP AND DISPOSE AUTOMATION ENGINE
        // ==========================================

        private void DisposeAutomationEngine()
        {
            if (automationEngineDisposed)
                return;

            automationEngineDisposed = true;

            if (automationEngine != null)
            {
                automationEngine.AutomationExecuted -=
                    AutomationEngine_AutomationExecuted;

                automationEngine.Stop();

                automationEngine.Dispose();

                automationEngine = null;
            }
        }


        protected override void OnFormClosed(
            FormClosedEventArgs e)
        {
            DisposeAutomationEngine();

            base.OnFormClosed(e);
        }


        // ==========================================
        // CLEAR CURRENT PAGE
        // ==========================================

        private void ClearMainArea()
        {
            pnlMainArea.SuspendLayout();

            try
            {
                while (pnlMainArea.Controls.Count > 0)
                {
                    Control control =
                        pnlMainArea.Controls[0];

                    pnlMainArea.Controls.Remove(control);

                    control.Dispose();
                }
            }
            finally
            {
                pnlMainArea.ResumeLayout();
            }
        }


        // ==========================================
        // AUTOMATION PAGE
        // ==========================================

        private void button5_Click(
            object sender,
            EventArgs e)
        {
            auth page = new auth();

            ClearMainArea();

            page.Dock = DockStyle.None;

            page.Location = new Point(0, 0);

            pnlMainArea.Controls.Add(page);

            pnlProfileMenu.Visible = false;

            pnlNotificationsMenu.Visible = false;
        }


        // ==========================================
        // OPEN DEVICES PAGE
        // ==========================================

        public void OpenDevicesPage()
        {
            btnDevices.PerformClick();
        }


        // ==========================================
        // PROFILE MENU
        // ==========================================

        private void picProfile_Click(
            object sender,
            EventArgs e)
        {
            if (pnlProfileMenu.Visible)
            {
                pnlProfileMenu.Visible = false;

                return;
            }

            Point position =
                this.PointToClient(
                    picProfile.PointToScreen(
                        Point.Empty
                    )
                );

            int x =
                position.X +
                picProfile.Width -
                pnlProfileMenu.Width;

            int y =
                position.Y +
                picProfile.Height + 5;

            pnlProfileMenu.Location =
                new Point(
                    Math.Max(
                        0,
                        Math.Min(
                            x,
                            ClientSize.Width -
                            pnlProfileMenu.Width
                        )
                    ),
                    y
                );

            pnlProfileMenu.BringToFront();

            pnlProfileMenu.Visible = true;
        }


        // ==========================================
        // MY PROFILE
        // ==========================================

        private void btnMyProfile_Click(
            object sender,
            EventArgs e)
        {
            ProfileControl page =
                new ProfileControl();

            ClearMainArea();

            page.Dock = DockStyle.Fill;

            pnlMainArea.Controls.Add(page);

            pnlProfileMenu.Visible = false;
        }


        // ==========================================
        // ACCOUNT SETTINGS
        // ==========================================

        private void btnAccountSettings_Click(
            object sender,
            EventArgs e)
        {
            AccountSettingsControl page =
                new AccountSettingsControl();

            ClearMainArea();

            page.Dock = DockStyle.Fill;

            pnlMainArea.Controls.Add(page);

            pnlProfileMenu.Visible = false;

            pnlProfileMenu.BringToFront();
        }


        // ==========================================
        // LOGIN
        // ==========================================

        private void btnOpenLogin_Click(
            object sender,
            EventArgs e)
        {
            // Prevent opening a second login session
            // while the current user is logged in.

            if (UserSession.IsLoggedIn)
            {
                MessageBox.Show(
                    "Please log out before signing in " +
                    "with another account.",

                    "Smart Home",

                    MessageBoxButtons.OK,

                    MessageBoxIcon.Information
                );

                return;
            }

            using (
                WinFormsApp2.Forms.LoginForm login =
                    new WinFormsApp2.Forms.LoginForm()
            )
            {
                login.ShowDialog(this);
            }
        }


        // ==========================================
        // LOGOUT
        // ==========================================

        private void btnLogout_Click(
            object sender,
            EventArgs e)
        {
            using (
                LogoutConfirmForm confirm =
                    new LogoutConfirmForm()
            )
            {
                if (confirm.ShowDialog(this) ==
                    DialogResult.OK)
                {
                    this.Close();
                }
            }
        }


        // ==========================================
        // NOTIFICATIONS MENU
        // ==========================================

        private void btnNotifications_Click(
            object sender,
            EventArgs e)
        {
            pnlNotificationsMenu.Visible =
                !pnlNotificationsMenu.Visible;

            if (pnlNotificationsMenu.Visible)
            {
                pnlProfileMenu.Visible = false;
                LoadNotificationPopup();

                Control bell = (Control)sender;

                Point position =
                    this.PointToClient(
                        bell.PointToScreen(
                            Point.Empty
                        )
                    );

                int x =
                    position.X +
                    bell.Width -
                    pnlNotificationsMenu.Width;

                int y =
                    position.Y +
                    bell.Height + 5;

                pnlNotificationsMenu.Location =
                    new Point(
                        Math.Max(
                            0,
                            Math.Min(
                                x,
                                ClientSize.Width -
                                pnlNotificationsMenu.Width
                            )
                        ),
                        y
                    );

                pnlNotificationsMenu.BringToFront();
            }
        }


        // ==========================================
        // VIEW ALL NOTIFICATIONS
        // ==========================================

        private void btnViewAllNotifications_Click(
            object sender,
            EventArgs e)
        {
            NotificationsControl page =
                new NotificationsControl();

            ClearMainArea();

            page.Dock = DockStyle.Fill;

            pnlMainArea.Controls.Add(page);

            pnlNotificationsMenu.Visible = false;

            pnlProfileMenu.Visible = false;
        }


        // ==========================================
        // ROOMS PAGE
        // ==========================================

        private void btnRooms_Click(
            object sender,
            EventArgs e)
        {
            RoomsOverviewControl page =
                new RoomsOverviewControl();

            ClearMainArea();

            page.Dock = DockStyle.Fill;

            pnlMainArea.Controls.Add(page);

            pnlProfileMenu.Visible = false;

            pnlNotificationsMenu.Visible = false;
        }


        // ==========================================
        // SECURITY PAGE
        // ==========================================

        private void btnsecurity_Click(
            object sender,
            EventArgs e)
        {
            SecurityUserControl page = new SecurityUserControl();

            ClearMainArea();

            page.Dock = DockStyle.Fill;

            pnlMainArea.Controls.Add(page);

            pnlProfileMenu.Visible = false;

            pnlNotificationsMenu.Visible = false;
        }


        // ==========================================
        // DEVICES PAGE
        // ==========================================

        private void btnDevices_Click(
            object sender,
            EventArgs e)
        {
            DevicesControl page =
                new DevicesControl();

            ClearMainArea();

            page.Dock = DockStyle.Fill;

            pnlMainArea.Controls.Add(page);

            pnlProfileMenu.Visible = false;

            pnlNotificationsMenu.Visible = false;
        }


        // ==========================================
        // ENERGY PAGE
        // ==========================================

        private void btnenergy_Click(
            object sender,
            EventArgs e)
        {
            SmartHome.Energycontrol page =
                new SmartHome.Energycontrol();

            ClearMainArea();

            page.Dock = DockStyle.Fill;

            pnlMainArea.Controls.Add(page);

            pnlProfileMenu.Visible = false;

            pnlNotificationsMenu.Visible = false;
        }


        // ==========================================
        // HOME PAGE
        // ==========================================

        private void btnHome_Click(
            object sender,
            EventArgs e)
        {
            Smarthome_.net9.dashboard page =
                new Smarthome_.net9.dashboard();

            ClearMainArea();

            page.Dock = DockStyle.Fill;

            pnlMainArea.Controls.Add(page);

            pnlProfileMenu.Visible = false;

            pnlNotificationsMenu.Visible = false;
        }


        // ==========================================
        // LIGHTING PAGE
        // ==========================================

        private void btnlight_Click(
            object sender,
            EventArgs e)
        {
            LightingDashboardUserControl page =
                new LightingDashboardUserControl();

            ClearMainArea();

            page.Dock = DockStyle.Top;

            page.Height = 1450;

            pnlMainArea.Controls.Add(page);

            pnlProfileMenu.Visible = false;

            pnlNotificationsMenu.Visible = false;
        }
    }
}
```

### `classes/DeviceRepository.cs`

```csharp
using System.Data;
using Microsoft.Data.SqlClient;

namespace WinFormsApp2.classes
{
    internal sealed record DeviceRoom(int RoomId, string Name);

    internal sealed record DeviceRecord(int DeviceId, DeviceRoom Room, string Name,
        string Type, string Connection, bool IsOn, bool IsOnline);

    internal sealed record DeviceSnapshot(List<DeviceRoom> Rooms, List<DeviceRecord> Devices);

    internal sealed record DeviceInput(int RoomId, string Name, string Type, string Connection);

    internal sealed record DeviceDependencies(long EnergyReadings, long RoutineActions,
        long AutomationRules, long SecurityEvents);

    internal enum DeviceDeleteResult { Unavailable, DependenciesChanged, Deleted }

    internal static class DeviceRepository
    {
        internal static async Task<DeviceSnapshot> LoadSnapshotAsync(int userId, CancellationToken cancellationToken)
        {
            using var connection = DatabaseConnection.GetConnection();
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT RoomID, RoomName FROM dbo.Rooms
                WHERE UserID = @UserID ORDER BY RoomName, RoomID;

                SELECT D.DeviceID, R.RoomID, R.RoomName, D.DeviceName, D.DeviceType,
                       D.ConnectionType, D.IsOn, D.IsOnline
                FROM dbo.Devices D INNER JOIN dbo.Rooms R ON R.RoomID = D.RoomID
                WHERE R.UserID = @UserID
                ORDER BY D.DeviceName, D.DeviceID;
                """;
            command.Parameters.Add(IntParameter("@UserID", userId));

            var rooms = new List<DeviceRoom>();
            var devices = new List<DeviceRecord>();
            using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                rooms.Add(new DeviceRoom(reader.GetInt32(0), reader.GetString(1)));

            await reader.NextResultAsync(cancellationToken).ConfigureAwait(false);
            while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            {
                devices.Add(new DeviceRecord(reader.GetInt32(0),
                    new DeviceRoom(reader.GetInt32(1), reader.GetString(2)),
                    reader.GetString(3), reader.GetString(4), reader.GetString(5),
                    reader.GetBoolean(6), reader.GetBoolean(7)));
            }

            return new DeviceSnapshot(rooms, devices);
        }

        internal static List<DeviceRecord> LoadDevices() => LoadDevices(null);

        internal static List<DeviceRecord> LoadDevices(int? roomId)
        {
            using var rows = DatabaseHelper.ExecuteQuery("""
                SELECT D.DeviceID, D.RoomID, R.RoomName, D.DeviceName, D.DeviceType,
                       D.ConnectionType, D.IsOn, D.IsOnline
                FROM dbo.Devices D INNER JOIN dbo.Rooms R ON R.RoomID = D.RoomID
                WHERE R.UserID = @UserID AND (@RoomID IS NULL OR D.RoomID = @RoomID)
                ORDER BY D.DeviceName, D.DeviceID;
                """, SessionUser(), new("@RoomID", SqlDbType.Int) { Value = (object?)roomId ?? DBNull.Value });

            return rows.AsEnumerable().Select(row => new DeviceRecord(
                row.Field<int>("DeviceID"),
                new DeviceRoom(row.Field<int>("RoomID"), row.Field<string>("RoomName")!),
                row.Field<string>("DeviceName")!, row.Field<string>("DeviceType")!,
                row.Field<string>("ConnectionType")!, row.Field<bool>("IsOn"),
                row.Field<bool>("IsOnline"))).ToList();
        }

        internal static bool Save(DeviceInput input, int? deviceId)
        {
            string name = input.Name.Trim();
            string type = input.Type.Trim();
            string connection = input.Connection.Trim();
            if (input.RoomId <= 0 || name.Length is 0 or > 100 ||
                type.Length is 0 or > 50 || connection.Length is 0 or > 50)
            {
                throw new ArgumentException(
                    "Select a room and enter a device name, type, and connection. The limits are 100 characters for names and 50 for types and connections.");
            }

            SqlParameter[] parameters =
            [
                SessionUser(),
                IntParameter("@RoomID", input.RoomId),
                new("@DeviceName", SqlDbType.NVarChar, 100) { Value = name },
                new("@DeviceType", SqlDbType.NVarChar, 50) { Value = type },
                new("@ConnectionType", SqlDbType.NVarChar, 50) { Value = connection }
            ];

            if (deviceId is int id)
            {
                return DatabaseHelper.ExecuteNonQuery("""
                    UPDATE D SET RoomID = Destination.RoomID, DeviceName = @DeviceName,
                                 DeviceType = @DeviceType, ConnectionType = @ConnectionType
                    FROM dbo.Devices D
                    INNER JOIN dbo.Rooms SourceRoom ON SourceRoom.RoomID = D.RoomID
                    INNER JOIN dbo.Rooms Destination ON Destination.RoomID = @RoomID
                    WHERE D.DeviceID = @DeviceID AND SourceRoom.UserID = @UserID
                                                 AND Destination.UserID = @UserID;
                    """, [.. parameters, IntParameter("@DeviceID", id)]) == 1;
            }

            return DatabaseHelper.ExecuteNonQuery("""
                INSERT INTO dbo.Devices (RoomID, DeviceName, DeviceType, ConnectionType, IsOn, IsOnline)
                SELECT RoomID, @DeviceName, @DeviceType, @ConnectionType, 0, 1
                FROM dbo.Rooms WHERE RoomID = @RoomID AND UserID = @UserID;
                """, parameters) == 1;
        }

        internal static bool SetPower(DeviceRecord device, bool isOn)
        {
            return DatabaseHelper.ExecuteNonQuery("""
                UPDATE D SET IsOn = @IsOn
                FROM dbo.Devices D INNER JOIN dbo.Rooms R ON R.RoomID = D.RoomID
                WHERE D.DeviceID = @DeviceID AND R.UserID = @UserID
                  AND D.IsOnline = 1 AND D.IsOn = @ExpectedState;
                """, SessionUser(), IntParameter("@DeviceID", device.DeviceId),
                new("@IsOn", SqlDbType.Bit) { Value = isOn },
                new("@ExpectedState", SqlDbType.Bit) { Value = device.IsOn }) == 1;
        }

        // The same preview runs again under serializable isolation before deleting.
        private const string DeletePreviewQuery = """
            SELECT (SELECT COUNT_BIG(*) FROM dbo.EnergyReadings WHERE DeviceID = D.DeviceID),
                   (SELECT COUNT_BIG(*) FROM dbo.RoutineActions WHERE DeviceID = D.DeviceID),
                   (SELECT COUNT_BIG(*) FROM dbo.AutomationRules WHERE DeviceID = D.DeviceID),
                   (SELECT COUNT_BIG(*) FROM dbo.SecurityEvents WHERE DeviceID = D.DeviceID)
            FROM dbo.Devices D
            INNER JOIN dbo.Rooms R ON R.RoomID = D.RoomID
            WHERE D.DeviceID = @DeviceID AND R.UserID = @UserID;
            """;

        internal static DeviceDependencies? PreviewDelete(int deviceId)
        {
            using var connection = DatabaseConnection.GetConnection();
            using var command = new SqlCommand(DeletePreviewQuery, connection);
            command.Parameters.Add(SessionUser());
            command.Parameters.Add(IntParameter("@DeviceID", deviceId));
            connection.Open();
            return ReadDependencies(command);
        }

        internal static DeviceDeleteResult Delete(int deviceId, DeviceDependencies confirmed)
        {
            using var connection = DatabaseConnection.GetConnection();
            connection.Open();
            using var transaction = connection.BeginTransaction(IsolationLevel.Serializable);
            using var command = new SqlCommand(DeletePreviewQuery, connection, transaction);
            command.Parameters.Add(SessionUser());
            command.Parameters.Add(IntParameter("@DeviceID", deviceId));
            var current = ReadDependencies(command);
            if (current is null)
                return DeviceDeleteResult.Unavailable;
            if (current != confirmed)
                return DeviceDeleteResult.DependenciesChanged;

            command.CommandText = """
                SET XACT_ABORT ON;

                DELETE FROM dbo.EnergyReadings WHERE DeviceID = @DeviceID;
                DELETE FROM dbo.RoutineActions WHERE DeviceID = @DeviceID;
                DELETE FROM dbo.AutomationRules WHERE DeviceID = @DeviceID;
                DELETE FROM dbo.SecurityEvents WHERE DeviceID = @DeviceID;

                DELETE D FROM dbo.Devices D
                INNER JOIN dbo.Rooms R ON R.RoomID = D.RoomID
                WHERE D.DeviceID = @DeviceID AND R.UserID = @UserID;
                IF @@ROWCOUNT <> 1
                    THROW 50001, 'The device could not be deleted.', 1;
                """;

            // Disposing an uncommitted transaction rolls it back if the batch fails.
            command.ExecuteNonQuery();
            transaction.Commit();
            return DeviceDeleteResult.Deleted;
        }

        private static DeviceDependencies? ReadDependencies(SqlCommand command)
        {
            using var reader = command.ExecuteReader();
            return reader.Read()
                ? new DeviceDependencies(reader.GetInt64(0), reader.GetInt64(1),
                    reader.GetInt64(2), reader.GetInt64(3))
                : null;
        }

        private static SqlParameter SessionUser()
        {
            int userId = UserSession.UserID;
            if (userId <= 0)
                throw new InvalidOperationException("Sign in to manage your devices.");

            return IntParameter("@UserID", userId);
        }

        private static SqlParameter IntParameter(string name, int value) =>
            new(name, SqlDbType.Int) { Value = value };
    }
}
```

### `classes/RoomRepository.cs`

```csharp
using System.Data;
using System.Text.Json;
using Microsoft.Data.SqlClient;

namespace WinFormsApp2.classes;

internal sealed record RoomSummary(int Id, string Name, string Type, int Devices, int Online,
    int PoweredOn, decimal EnergyKwh);

internal sealed record RoomDependency(string Table, int Id, string Description, bool Shared);

internal sealed record RoomDeletePreview(int UserId, int RoomId, string Name, string Type,
    IReadOnlyList<RoomDependency> Records);

internal enum RoomDeleteResult { Deleted, Unavailable, Changed, SharedDependency }

internal static class RoomRepository
{
    internal static List<RoomSummary> LoadRooms()
    {
        using var table = DatabaseHelper.ExecuteQuery("""
            SELECT R.RoomID, R.RoomName, R.RoomType, COUNT(D.DeviceID) AS Devices,
                   COUNT(CASE WHEN D.IsOnline = 1 THEN 1 END) AS Online,
                   COUNT(CASE WHEN D.IsOn = 1 THEN 1 END) AS PoweredOn,
                   COALESCE(SUM(E.Kwh), 0) AS EnergyKwh
            FROM dbo.Rooms R
            LEFT JOIN dbo.Devices D ON D.RoomID = R.RoomID
            OUTER APPLY (
                SELECT SUM(EnergyKWh) AS Kwh FROM dbo.EnergyReadings WHERE DeviceID = D.DeviceID
            ) E
            WHERE R.UserID = @UserID
            GROUP BY R.RoomID, R.RoomName, R.RoomType
            ORDER BY R.RoomName, R.RoomID;
            """, UserParameter());

        return table.AsEnumerable().Select(row => new RoomSummary(
            row.Field<int>("RoomID"), row.Field<string>("RoomName")!, row.Field<string>("RoomType")!,
            row.Field<int>("Devices"), row.Field<int>("Online"), row.Field<int>("PoweredOn"),
            row.Field<decimal>("EnergyKwh"))).ToList();
    }

    internal static bool Save(int? roomId, string name, string type)
    {
        name = name.Trim();
        type = type.Trim();
        if (name.Length is 0 or > 100 || type.Length is 0 or > 50)
            throw new ArgumentException("Enter a room name of up to 100 characters and a room type of up to 50 characters.");

        return DatabaseHelper.ExecuteNonQuery(roomId.HasValue
            ? """
              UPDATE dbo.Rooms SET RoomName = @Name, RoomType = @Type
              WHERE RoomID = @RoomID AND UserID = @UserID;
              """
            : """
              INSERT dbo.Rooms (RoomName, RoomType, UserID) VALUES (@Name, @Type, @UserID);
              """,
            UserParameter(), new("@RoomID", SqlDbType.Int) { Value = (object?)roomId ?? DBNull.Value },
            new("@Name", SqlDbType.NVarChar, 100) { Value = name },
            new("@Type", SqlDbType.NVarChar, 50) { Value = type }) == 1;
    }

    internal static void SetPower(int roomId, IEnumerable<int> deviceIds, bool isOn)
    {
        DatabaseHelper.ExecuteNonQuery("""
            UPDATE D SET IsOn = @IsOn
            FROM dbo.Devices D
            JOIN dbo.Rooms R ON R.RoomID = D.RoomID
            JOIN OPENJSON(@Devices) WITH (DeviceID int '$') Selected ON Selected.DeviceID = D.DeviceID
            WHERE R.RoomID = @RoomID AND R.UserID = @UserID AND D.IsOnline = 1;
            """, UserParameter(), IntParameter("@RoomID", roomId),
            new("@Devices", SqlDbType.NVarChar, -1) { Value = JsonSerializer.Serialize(deviceIds.Distinct()) },
            new("@IsOn", SqlDbType.Bit) { Value = isOn });
    }

    private const string PreviewSql = """
        SELECT RoomName, RoomType FROM dbo.Rooms WHERE RoomID = @RoomID AND UserID = @UserID;

        WITH OwnedRoom AS (
            SELECT RoomID FROM dbo.Rooms WHERE RoomID = @RoomID AND UserID = @UserID
        ), RoomDevices AS (
            SELECT D.* FROM dbo.Devices D JOIN OwnedRoom R ON R.RoomID = D.RoomID
        ), RoomZones AS (
            SELECT Z.* FROM dbo.SecurityZones Z JOIN OwnedRoom R ON R.RoomID = Z.RoomID
        )
        SELECT 'Devices' AS Kind, D.DeviceID AS RecordID,
               CONCAT(D.DeviceName, ' (', D.DeviceType, ')') AS Description, 0 AS Shared
        FROM RoomDevices D
        UNION ALL
        SELECT 'Energy readings', E.ReadingID,
               CONCAT('Device #', E.DeviceID, ' | ', CONVERT(nvarchar(33), E.ReadingTime, 126), ' | ', E.EnergyKWh, ' kWh'), 0
        FROM dbo.EnergyReadings E JOIN RoomDevices D ON D.DeviceID = E.DeviceID
        UNION ALL
        SELECT 'Routine actions', A.ActionID,
               CONCAT(R.RoutineName, ' (routine #', R.RoutineID, ') | ', A.ActionType, ' | Device #', A.DeviceID),
               CASE WHEN R.UserID <> @UserID THEN 1 ELSE 0 END
        FROM dbo.RoutineActions A JOIN RoomDevices D ON D.DeviceID = A.DeviceID
        JOIN dbo.Routines R ON R.RoutineID = A.RoutineID
        UNION ALL
        SELECT 'Automation rules', A.RuleID, CONCAT(A.RuleName, ' | Device #', A.DeviceID),
               CASE WHEN A.UserID <> @UserID THEN 1 ELSE 0 END
        FROM dbo.AutomationRules A JOIN RoomDevices D ON D.DeviceID = A.DeviceID
        UNION ALL
        SELECT 'Security events', E.EventID,
               CONCAT(E.EventType, ' | Zone #', E.ZoneID, ' | Device #', COALESCE(CONVERT(varchar(12), E.DeviceID), 'none'),
                      ' | ', CONVERT(nvarchar(33), E.EventTime, 126)),
               CASE WHEN RoomZone.ZoneID IS NULL OR (E.DeviceID IS NOT NULL AND RoomDevice.DeviceID IS NULL)
                    THEN 1 ELSE 0 END
        FROM dbo.SecurityEvents E
        LEFT JOIN RoomZones RoomZone ON RoomZone.ZoneID = E.ZoneID
        LEFT JOIN RoomDevices RoomDevice ON RoomDevice.DeviceID = E.DeviceID
        WHERE RoomZone.ZoneID IS NOT NULL OR RoomDevice.DeviceID IS NOT NULL
        UNION ALL
        SELECT 'Security zones', Z.ZoneID, COALESCE(Z.Description, 'Security zone'), 0 FROM RoomZones Z
        UNION ALL
        SELECT 'Lighting settings', L.RoomID, CONCAT('Brightness ', L.Brightness, '% | ', L.LightColor), 0
        FROM dbo.LightingSettings L JOIN OwnedRoom R ON R.RoomID = L.RoomID
        UNION ALL
        SELECT 'Lighting history', L.HistoryID,
               CONCAT(CONVERT(nvarchar(33), L.RecordedAt, 126), ' | Brightness ', L.Brightness, '%'), 0
        FROM dbo.LightingHistory L JOIN OwnedRoom R ON R.RoomID = L.RoomID
        ORDER BY Kind, RecordID;
        """;

    internal static RoomDeletePreview? PreviewDelete(int roomId)
    {
        int userId = GetUserId();
        using var connection = DatabaseConnection.GetConnection();
        using var command = new SqlCommand(PreviewSql, connection);
        command.Parameters.Add(IntParameter("@UserID", userId));
        command.Parameters.Add(IntParameter("@RoomID", roomId));
        connection.Open();
        return ReadPreview(command, userId, roomId);
    }

    internal static RoomDeleteResult Delete(RoomDeletePreview confirmed)
    {
        int userId = GetUserId();
        if (userId != confirmed.UserId)
            return RoomDeleteResult.Unavailable;

        using var connection = DatabaseConnection.GetConnection();
        connection.Open();
        using var transaction = connection.BeginTransaction(IsolationLevel.Serializable);
        using var command = new SqlCommand(PreviewSql, connection, transaction);
        command.Parameters.Add(IntParameter("@UserID", userId));
        command.Parameters.Add(IntParameter("@RoomID", confirmed.RoomId));
        var current = ReadPreview(command, userId, confirmed.RoomId);
        if (current is null)
            return RoomDeleteResult.Unavailable;
        if (current.Records.Any(row => row.Shared))
            return RoomDeleteResult.SharedDependency;
        if (current.Name != confirmed.Name || current.Type != confirmed.Type ||
            !current.Records.SequenceEqual(confirmed.Records))
            return RoomDeleteResult.Changed;

        // The serializable preview holds the relevant keys and ranges until commit.
        command.CommandText = """
            SET XACT_ABORT ON;

            DELETE E FROM dbo.SecurityEvents E
            JOIN dbo.SecurityZones Z ON Z.ZoneID = E.ZoneID
            WHERE Z.RoomID = @RoomID;
            DELETE E FROM dbo.EnergyReadings E
            JOIN dbo.Devices D ON D.DeviceID = E.DeviceID WHERE D.RoomID = @RoomID;
            DELETE A FROM dbo.RoutineActions A
            JOIN dbo.Routines R ON R.RoutineID = A.RoutineID
            JOIN dbo.Devices D ON D.DeviceID = A.DeviceID
            WHERE D.RoomID = @RoomID AND R.UserID = @UserID;
            DELETE A FROM dbo.AutomationRules A
            JOIN dbo.Devices D ON D.DeviceID = A.DeviceID
            WHERE D.RoomID = @RoomID AND A.UserID = @UserID;
            DELETE FROM dbo.Devices WHERE RoomID = @RoomID;
            DELETE FROM dbo.SecurityZones WHERE RoomID = @RoomID;
            DELETE FROM dbo.LightingHistory WHERE RoomID = @RoomID;
            DELETE FROM dbo.LightingSettings WHERE RoomID = @RoomID;
            DELETE FROM dbo.Rooms WHERE RoomID = @RoomID AND UserID = @UserID;
            IF @@ROWCOUNT <> 1
                THROW 50002, 'The room could not be deleted.', 1;
            """;
        command.ExecuteNonQuery();
        transaction.Commit();
        return RoomDeleteResult.Deleted;
    }

    private static RoomDeletePreview? ReadPreview(SqlCommand command, int userId, int roomId)
    {
        using var reader = command.ExecuteReader();
        if (!reader.Read())
            return null;
        string name = reader.GetString(0);
        string type = reader.GetString(1);
        var records = new List<RoomDependency>();
        reader.NextResult();
        while (reader.Read())
            records.Add(new RoomDependency(reader.GetString(0), reader.GetInt32(1),
                reader.GetString(2), reader.GetInt32(3) != 0));
        return new RoomDeletePreview(userId, roomId, name, type, records.AsReadOnly());
    }

    private static int GetUserId() => UserSession.IsLoggedIn
        ? UserSession.UserID
        : throw new InvalidOperationException("Sign in to manage rooms.");

    private static SqlParameter UserParameter() => IntParameter("@UserID", GetUserId());
    private static SqlParameter IntParameter(string name, int value) =>
        new(name, SqlDbType.Int) { Value = value };
}
```

### `UserControls/DashboardControl.QuickControls.cs`

```csharp

using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;
using WinFormsApp2.classes;

namespace Smarthome_.net9
{
    public partial class dashboard
    {
        private void InitializeQuickControls()
        {
            // Lighting
            piclight.Cursor = Cursors.Hand;
            lblonn.Cursor = Cursors.Hand;

            piclight.Click += (s, e) =>
                ToggleQuickDevices("Lighting", "Smart light");

            lblonn.Click += (s, e) =>
                ToggleQuickDevices("Lighting", "Smart light");

            // Air Conditioning
            picsnow.Cursor = Cursors.Hand;
            lblonn2.Cursor = Cursors.Hand;

            picsnow.Click += (s, e) =>
                ToggleQuickDevices("Temperature", "Air conditioner");

            lblonn2.Click += (s, e) =>
                ToggleQuickDevices("Temperature", "Air conditioner");

            // Television
            pictureBox3.Cursor = Cursors.Hand;
            lblonn3.Cursor = Cursors.Hand;

            pictureBox3.Click += (s, e) =>
                ToggleQuickDevices("TV", "Smart TV");

            lblonn3.Click += (s, e) =>
                ToggleQuickDevices("TV", "Smart TV");

            // More
            lblmore.Cursor = Cursors.Hand;

            lblmore.Click += (s, e) =>
                OpenQuickDevicesPage();
        }

        private void ToggleQuickDevices(
            string deviceType,
            string alternativeType)
        {
            if (!UserSession.IsLoggedIn)
                return;

            try
            {
                string query = @"
                    UPDATE D
                    SET D.IsOn =
                        CASE
                            WHEN EXISTS
                            (
                                SELECT 1
                                FROM dbo.Devices D2
                                INNER JOIN dbo.Rooms R2
                                    ON D2.RoomID = R2.RoomID
                                WHERE R2.UserID = @UserID
                                  AND D2.DeviceType IN
                                      (@DeviceType, @AlternativeType)
                                  AND D2.IsOnline = 1
                                  AND D2.IsOn = 1
                            )
                            THEN 0
                            ELSE 1
                        END
                    FROM dbo.Devices D
                    INNER JOIN dbo.Rooms R
                        ON D.RoomID = R.RoomID
                    WHERE R.UserID = @UserID
                      AND D.DeviceType IN
                          (@DeviceType, @AlternativeType)
                      AND D.IsOnline = 1;";

                int rows = DatabaseHelper.ExecuteNonQuery(
                    query,

                    new SqlParameter(
                        "@UserID",
                        SqlDbType.Int)
                    {
                        Value = UserSession.UserID
                    },

                    new SqlParameter(
                        "@DeviceType",
                        SqlDbType.NVarChar,
                        50)
                    {
                        Value = deviceType
                    },

                    new SqlParameter(
                        "@AlternativeType",
                        SqlDbType.NVarChar,
                        50)
                    {
                        Value = alternativeType
                    }
                );

                if (rows == 0)
                {
                    MessageBox.Show(
                        "No online devices of this type found.",
                        "Quick Controls",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information
                    );

                    return;
                }

                LoadDeviceOverview();
                LoadEnergyUsage();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    "Unable to control devices.\n" +
                    ex.Message,
                    "Quick Controls Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
            }
        }

        private void RefreshQuickControlStatus(DataTable devices)
        {
            bool lightOn = false;
            bool acOn = false;
            bool tvOn = false;

            foreach (DataRow row in devices.Rows)
            {
                string type =
                    Convert.ToString(row["DeviceType"])
                    ?.Trim().ToLowerInvariant() ?? "";

                bool isOn =
                    Convert.ToBoolean(row["IsOn"]);

                if (!isOn || !row.Field<bool>("IsOnline"))
                    continue;

                if (type == "lighting" ||
                    type == "smart light")
                {
                    lightOn = true;
                }

                if (type == "temperature" ||
                    type == "air conditioner")
                {
                    acOn = true;
                }

                if (type == "tv" ||
                    type == "smart tv")
                {
                    tvOn = true;
                }
            }

            SetQuickStatus(lblonn, lightOn);
            SetQuickStatus(lblonn2, acOn);
            SetQuickStatus(lblonn3, tvOn);
        }

        private void SetQuickStatus(
            Label label,
            bool isOn)
        {
            SetLabel(label, isOn ? "On" : "Off", isOn ? Color.LimeGreen : Color.LightGray);
        }

        private void OpenQuickDevicesPage()
        {
            if (FindForm() is WinFormsApp2.main parent)
            {
                parent.OpenDevicesPage();
            }
        }
    }
}
```

### `classes/EnergyConsumptionSimulator.cs`

```csharp
using System.Data;
using System.Diagnostics;
using System.Text.Json;
using Microsoft.Data.SqlClient;

namespace WinFormsApp2.classes;

internal sealed class EnergyConsumptionSimulator(int userId)
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(30);
    private readonly object lifecycle = new();
    private readonly CancellationTokenSource cancellation = new();
    private readonly Dictionary<int, decimal> remainders = [];
    private Task? runTask;
    private Task? stopTask;

    internal int UserId => userId;
    internal event EventHandler? ReadingsRecorded;

    internal void Start()
    {
        lock (lifecycle)
        {
            if (stopTask is null && UserSession.UserID == userId && userId > 0)
                runTask ??= RunAsync(cancellation.Token);
        }
    }

    internal Task StopAsync()
    {
        lock (lifecycle)
            return stopTask ??= StopCoreAsync();
    }

    private async Task StopCoreAsync()
    {
        try
        {
            await cancellation.CancelAsync().ConfigureAwait(false);
            if (runTask is not null)
                await runTask.ConfigureAwait(false);
        }
        finally
        {
            cancellation.Dispose();
        }
    }

    private async Task RunAsync(CancellationToken token)
    {
        using var timer = new PeriodicTimer(Interval);
        long previousTick = Stopwatch.GetTimestamp();
        try
        {
            while (await timer.WaitForNextTickAsync(token).ConfigureAwait(false))
            {
                if (UserSession.UserID != userId)
                    return;

                long now = Stopwatch.GetTimestamp();
                TimeSpan elapsed = Stopwatch.GetElapsedTime(previousTick, now);
                previousTick = now;

                // A suspended process cannot observe device state during missed intervals.
                if (elapsed > Interval)
                    elapsed = Interval;

                try
                {
                    if (await RecordIntervalAsync(DateTimeOffset.UtcNow, elapsed, token).ConfigureAwait(false) > 0)
                        ReadingsRecorded?.Invoke(this, EventArgs.Empty);
                }
                catch (SqlException ex) when (!token.IsCancellationRequested)
                {
                    Debug.WriteLine($"Energy simulation for user {userId} failed. {ex}");
                }
                catch (InvalidOperationException ex)
                {
                    Debug.WriteLine($"Energy simulation for user {userId} failed. {ex}");
                }
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // The owning session closed.
        }
        catch (SqlException) when (token.IsCancellationRequested)
        {
            // SqlClient can report a canceled command as a SQL error.
        }
    }

    private async Task<int> RecordIntervalAsync(DateTimeOffset sampleTime, TimeSpan elapsed, CancellationToken token)
    {
        if (elapsed <= TimeSpan.Zero || UserSession.UserID != userId)
            return 0;

        using var connection = DatabaseConnection.GetConnection();
        await connection.OpenAsync(token).ConfigureAwait(false);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(token).ConfigureAwait(false);
        using var command = new SqlCommand("""
            DECLARE @Result int;
            EXEC @Result = sys.sp_getapplock
                @Resource = @LockName, @LockMode = 'Exclusive', @LockOwner = 'Transaction',
                @LockTimeout = 0;
            SELECT @Result;
            """, connection, transaction);
        command.Parameters.Add("@LockName", SqlDbType.NVarChar, 255).Value = $"SmartHome.EnergySimulator.{userId}";
        int lockResult = (int)(await command.ExecuteScalarAsync(token).ConfigureAwait(false))!;
        if (lockResult == -1)
            return 0; // Another instance is recording this user's interval.
        if (lockResult < 0)
            throw new InvalidOperationException($"Could not acquire the energy simulator lock ({lockResult}).");

        DateTime readingTime = GetReadingTime(sampleTime);
        command.Parameters.Clear();
        command.Parameters.Add("@UserID", SqlDbType.Int).Value = userId;
        command.Parameters.Add(new SqlParameter("@ReadingTime", SqlDbType.DateTime2) { Scale = 7, Value = readingTime });
        command.CommandText = """
            SELECT D.DeviceID, D.DeviceType
            FROM dbo.Devices D WITH (UPDLOCK)
            INNER JOIN dbo.Rooms R WITH (HOLDLOCK) ON R.RoomID = D.RoomID
            WHERE R.UserID = @UserID AND D.IsOn = 1 AND D.IsOnline = 1
              AND NOT EXISTS (
                  SELECT 1 FROM dbo.EnergyReadings E
                  WHERE E.DeviceID = D.DeviceID AND E.ReadingTime = @ReadingTime
              );
            """;

        var readings = new List<Reading>();
        var nextRemainders = new Dictionary<int, decimal>();
        using (var reader = await command.ExecuteReaderAsync(token).ConfigureAwait(false))
        {
            while (await reader.ReadAsync(token).ConfigureAwait(false))
            {
                int deviceId = reader.GetInt32(0);
                decimal exact = EstimateWatts(reader.GetString(1)) * elapsed.Ticks
                    / (1000m * TimeSpan.TicksPerHour);
                exact += remainders.GetValueOrDefault(deviceId);
                decimal stored = Math.Max(0, decimal.Round(exact, 4, MidpointRounding.AwayFromZero));
                readings.Add(new Reading(deviceId, stored));
                nextRemainders.Add(deviceId, exact - stored);
            }
        }

        if (readings.Count == 0 || UserSession.UserID != userId)
            return 0;

        command.Parameters.Add("@Readings", SqlDbType.NVarChar, -1).Value = JsonSerializer.Serialize(readings);
        command.CommandText = """
            INSERT dbo.EnergyReadings (DeviceID, ReadingTime, EnergyKWh)
            SELECT D.DeviceID, @ReadingTime, Reading.Kwh
            FROM OPENJSON(@Readings) WITH (DeviceId int, Kwh decimal(12,4)) Reading
            INNER JOIN dbo.Devices D ON D.DeviceID = Reading.DeviceId
            INNER JOIN dbo.Rooms R ON R.RoomID = D.RoomID
            WHERE R.UserID = @UserID AND D.IsOn = 1 AND D.IsOnline = 1
              AND NOT EXISTS (
                  SELECT 1 FROM dbo.EnergyReadings E
                  WHERE E.DeviceID = D.DeviceID AND E.ReadingTime = @ReadingTime
              );
            """;
        int inserted = await command.ExecuteNonQueryAsync(token).ConfigureAwait(false);
        if (inserted != readings.Count || UserSession.UserID != userId)
            return 0; // Disposal rolls back this batch and leaves the carry unchanged.

        token.ThrowIfCancellationRequested();
        await transaction.CommitAsync(token).ConfigureAwait(false);
        foreach (var (deviceId, remainder) in nextRemainders)
            remainders[deviceId] = remainder;
        return inserted;
    }

    private static DateTime GetReadingTime(DateTimeOffset sampleTime)
    {
        long utcTicks = sampleTime.UtcTicks;
        var slot = new DateTimeOffset(utcTicks - utcTicks % Interval.Ticks, TimeSpan.Zero);
        var local = slot.ToLocalTime();
        // Keep existing local-date chart grouping while distinguishing repeated daylight-saving slots.
        return TimeZoneInfo.Local.IsAmbiguousTime(local.DateTime)
            ? local.DateTime.AddTicks((long)local.Offset.TotalMinutes + 1441)
            : local.DateTime;
    }

    // Typical running watts, not measured usage. Generic types use a modest smart-device estimate.
    internal static int EstimateWatts(string deviceType) => string.Join(" ", deviceType.Trim().ToUpperInvariant()
        .Split([' ', '-', '_', '\t'], StringSplitOptions.RemoveEmptyEntries)) switch
    {
        "LIGHTING" or "LIGHT" or "SMART LIGHT" or "BULB" or "SMART BULB" or "LED" => 9,
        "CAMERA" or "SECURITY CAMERA" or "SMART CAMERA" or "SECURITY" => 8,
        "LOCK" or "SMART LOCK" or "DOOR LOCK" or "SMART DOOR LOCK" or "SMOKE DETECTOR" or "MOTION SENSOR" => 2,
        "TV" or "SMART TV" or "TELEVISION" or "ENTERTAINMENT" => 100,
        "AC" or "SMART AC" or "AIR CONDITIONER" or "SMART AIR CONDITIONER" => 1200,
        "TEMPERATURE" or "THERMOSTAT" or "SMART THERMOSTAT" or "CLIMATE" => 5,
        "SMART PLUG" or "SMART OUTLET" or "PLUG" => 2,
        "GARAGE DOOR" or "GARAGE CONTROLLER" or "GARAGE" => 8,
        "CURTAIN CONTROLLER" or "CURTAINS" or "SMART CURTAINS" => 5,
        "SPEAKER" or "SMART SPEAKER" or "SOUNDBAR" => 15,
        "FRIDGE" or "REFRIGERATOR" => 120,
        "FAN" or "SMART FAN" => 45,
        "HEATER" or "SPACE HEATER" => 1500,
        "WASHING MACHINE" or "WASHER" => 500,
        _ => 25
    };

    private sealed record Reading(int DeviceId, decimal Kwh);
}
```

### `classes/AutomationActionExecutor.cs`

```csharp

using System;
using System.Data;
using Microsoft.Data.SqlClient;

namespace WinFormsApp2.classes
{
    public static class AutomationActionExecutor
    {
        // ==========================================
        // EXECUTION RESULT
        // ==========================================

        public sealed class ExecutionResult
        {
            public string Status { get; set; } = "";

            public int AffectedDevices { get; set; }

            public string? ErrorMessage { get; set; }
        }


        // ==========================================
        // EXECUTE AUTOMATION ACTION
        // ==========================================

        public static ExecutionResult ExecuteAction(
            SqlConnection connection,
            SqlTransaction transaction,
            int userID,
            string actionType,
            int? deviceID,
            string? actionValue)
        {
            string action =
                actionType.Trim().ToLowerInvariant();

            switch (action)
            {
                case "turn on lights":

                    return UpdateDeviceState(
                        connection,
                        transaction,
                        userID,
                        deviceID,
                        "Lighting",
                        true
                    );


                case "turn off lights":

                    return UpdateDeviceState(
                        connection,
                        transaction,
                        userID,
                        deviceID,
                        "Lighting",
                        false
                    );


                case "activate security":

                    return UpdateDeviceState(
                        connection,
                        transaction,
                        userID,
                        deviceID,
                        "Security",
                        true
                    );


                case "deactivate security":

                    return UpdateDeviceState(
                        connection,
                        transaction,
                        userID,
                        deviceID,
                        "Security",
                        false
                    );


                case "turn on tv":

                    return UpdateDeviceState(
                        connection,
                        transaction,
                        userID,
                        deviceID,
                        "TV",
                        true
                    );


                case "turn off tv":

                    return UpdateDeviceState(
                        connection,
                        transaction,
                        userID,
                        deviceID,
                        "TV",
                        false
                    );


                case "turn on device":

                    if (!deviceID.HasValue)
                    {
                        return Skipped(
                            "No device selected."
                        );
                    }

                    return UpdateDeviceState(
                        connection,
                        transaction,
                        userID,
                        deviceID,
                        null,
                        true
                    );


                case "turn off device":

                    if (!deviceID.HasValue)
                    {
                        return Skipped(
                            "No device selected."
                        );
                    }

                    return UpdateDeviceState(
                        connection,
                        transaction,
                        userID,
                        deviceID,
                        null,
                        false
                    );


                case "dim lights":

                    return Skipped(
                        "Brightness control is not " +
                        "integrated yet."
                    );


                case "set temperature":

                    return Skipped(
                        "Temperature control is not " +
                        "integrated yet."
                    );


                case "lock doors":

                    return Skipped(
                        "Door lock control is not " +
                        "integrated yet."
                    );


                case "send notification":

                    return Skipped(
                        "Notification execution is not " +
                        "integrated yet."
                    );


                default:

                    return Skipped(
                        "Unsupported action: " +
                        actionType
                    );
            }
        }


        // ==========================================
        // UPDATE DEVICE STATE
        // ==========================================

        private static ExecutionResult UpdateDeviceState(
            SqlConnection connection,
            SqlTransaction transaction,
            int userID,
            int? deviceID,
            string? deviceType,
            bool isOn)
        {
            string query = @"

                UPDATE D

                SET D.IsOn = @IsOn

                FROM dbo.Devices D

                INNER JOIN dbo.Rooms R
                    ON D.RoomID = R.RoomID

                WHERE R.UserID = @UserID

                AND D.IsOnline = 1

                AND D.IsOn <> @IsOn

                AND
                (
                    @DeviceID IS NULL
                    OR D.DeviceID = @DeviceID
                )

                AND
                (
                    @DeviceType IS NULL
                    OR D.DeviceType = @DeviceType
                );
            ";

            using SqlCommand command =
                new SqlCommand(
                    query,
                    connection,
                    transaction
                );

            command.Parameters.Add(
                "@UserID",
                SqlDbType.Int
            ).Value = userID;


            command.Parameters.Add(
                "@DeviceID",
                SqlDbType.Int
            ).Value =
                deviceID.HasValue
                    ? (object)deviceID.Value
                    : DBNull.Value;


            command.Parameters.Add(
                "@DeviceType",
                SqlDbType.NVarChar,
                50
            ).Value =
                deviceType != null
                    ? (object)deviceType
                    : DBNull.Value;


            command.Parameters.Add(
                "@IsOn",
                SqlDbType.Bit
            ).Value = isOn;


            int affectedDevices =
                command.ExecuteNonQuery();


            if (affectedDevices == 0)
            {
                return Skipped(
                    "No matching online devices " +
                    "require a state change."
                );
            }


            return new ExecutionResult
            {
                Status = "Success",

                AffectedDevices = affectedDevices,

                ErrorMessage = null
            };
        }


        // ==========================================
        // SKIPPED RESULT
        // ==========================================

        private static ExecutionResult Skipped(
            string message)
        {
            return new ExecutionResult
            {
                Status = "Skipped",

                AffectedDevices = 0,

                ErrorMessage = message
            };
        }
    }
}
```

### `Database/22_CreateLightingSettings.sql`

```sql
USE SmartHomeDB;
GO

IF OBJECT_ID('dbo.LightingSettings', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.LightingSettings
    (
        RoomID INT PRIMARY KEY,

        Brightness TINYINT NOT NULL
            DEFAULT (0),

        LightColor CHAR(7) NOT NULL
            DEFAULT ('#7B48F6'),

        IsFavorite BIT NOT NULL
            DEFAULT (0),

        IsAutoOffEnabled BIT NOT NULL
            DEFAULT (0),

        AutoOffMinutes INT NOT NULL
            DEFAULT (30),

        UpdatedAt DATETIME2 NOT NULL
            DEFAULT SYSDATETIME(),

        CONSTRAINT FK_LightingSettings_Rooms
            FOREIGN KEY (RoomID)
            REFERENCES dbo.Rooms(RoomID),

        CONSTRAINT CK_LightingSettings_Brightness
            CHECK (Brightness BETWEEN 0 AND 100),

        CONSTRAINT CK_LightingSettings_AutoOff
            CHECK (AutoOffMinutes > 0)
    );
END;
GO

SELECT * FROM dbo.LightingSettings;
```

### `Database/23_CreateLightingHistory.sql`

```sql
USE SmartHomeDB;
GO

IF OBJECT_ID('dbo.LightingHistory', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.LightingHistory
    (
        HistoryID INT IDENTITY(1,1)
            PRIMARY KEY,

        RoomID INT NOT NULL,

        Brightness TINYINT NOT NULL,

        RecordedAt DATETIME2 NOT NULL
            DEFAULT SYSDATETIME(),

        CONSTRAINT FK_LightingHistory_Rooms
            FOREIGN KEY (RoomID)
            REFERENCES dbo.Rooms(RoomID),

        CONSTRAINT CK_LightingHistory_Brightness
            CHECK (Brightness BETWEEN 0 AND 100)
    );
END;
GO

SELECT * FROM dbo.LightingHistory;
```

### `Database/24_InsertLightingSettings.sql`

```sql
USE SmartHomeDB;
GO

INSERT INTO dbo.LightingSettings
(
    RoomID,
    Brightness,
    LightColor,
    IsFavorite,
    IsAutoOffEnabled,
    AutoOffMinutes
)
SELECT
    R.RoomID,
    L.Brightness,
    '#7B48F6',
    L.IsFavorite,
    0,
    30
FROM dbo.Rooms R
JOIN
(
    VALUES
        ('Living Room', 75, 1),
        ('Bedroom',     60, 1),
        ('Kitchen',     80, 1),
        ('Bathroom',     0, 0)
) L (RoomName, Brightness, IsFavorite)
    ON R.RoomName = L.RoomName
WHERE R.UserID = 1
AND NOT EXISTS
(
    SELECT 1
    FROM dbo.LightingSettings S
    WHERE S.RoomID = R.RoomID
);

SELECT R.RoomName, L.*
FROM dbo.LightingSettings L
JOIN dbo.Rooms R
    ON L.RoomID = R.RoomID;
```

### `Database/25_InsertLightingHistory.sql`

```sql
USE SmartHomeDB;
GO

DECLARE @Now DATETIME2 = SYSDATETIME();

INSERT INTO dbo.LightingHistory
(
    RoomID,
    Brightness,
    RecordedAt
)
SELECT
    R.RoomID,
    H.Brightness,
    DATEADD(MINUTE, H.MinuteOffset, @Now)
FROM dbo.Rooms R
JOIN
(
    VALUES
        ('Living Room', 75, -60),
        ('Living Room', 75, -30),
        ('Living Room', 75,   0),

        ('Bedroom', 60, -60),
        ('Bedroom',  0, -30),
        ('Bedroom', 60,   0),

        ('Kitchen', 80, -60),
        ('Kitchen', 80, -30),
        ('Kitchen', 80,   0),

        ('Bathroom', 0, -60),
        ('Bathroom', 0, -30),
        ('Bathroom', 0,   0)

) H (RoomName, Brightness, MinuteOffset)
    ON R.RoomName = H.RoomName
WHERE R.UserID = 1
AND NOT EXISTS
(
    SELECT 1
    FROM dbo.LightingHistory LH
    WHERE LH.RoomID = R.RoomID
);

SELECT * FROM dbo.LightingHistory;
```

### `Database/26_VerifyLightingDatabase.sql`

```sql
USE SmartHomeDB;
GO

SELECT *
FROM dbo.LightingSettings;

SELECT *
FROM dbo.LightingHistory;

SELECT
    R.RoomName,
    L.Brightness,
    L.LightColor,
    L.IsFavorite,
    L.IsAutoOffEnabled,
    L.AutoOffMinutes
FROM dbo.LightingSettings L
JOIN dbo.Rooms R
    ON L.RoomID = R.RoomID
WHERE R.UserID = 1;
```

### `classes/LightingRepository.cs`

```csharp
using System.Data;
using Microsoft.Data.SqlClient;

namespace WinFormsApp2.classes;

internal sealed record LightingDevice(int Id, int RoomId, string Room, string RoomType, string Name,
    bool On, bool Online, int Level, string Color, bool Favorite, bool SupportsColor)
{
    internal int Brightness => On ? Level : 0;
}

internal sealed record LightingSample(int RoomId, int Brightness, DateTime Time);
internal sealed record LightingSnapshot(List<LightingDevice> Devices, List<LightingSample> History);
internal enum LightingAction { Power, Brightness, Color, Favorite, Settings, Night, Relax }
internal sealed record LightingChange(LightingAction Action, int? DeviceId = null, int? RoomId = null,
    bool? On = null, int? Brightness = null, string? Color = null, bool? ExpectedPower = null);
internal sealed record LightingResult(int Matched, int Online, int Eligible, int Changed);

internal sealed class LightingRepository
{
    private const string TypeSql = """
        LOWER(LTRIM(RTRIM(REPLACE(REPLACE(D.DeviceType, '-', ' '), '_', ' '))))
        """;
    private const string ColorTypes = "('lighting','smart light','light','smart bulb','bulb','rgb light','color light','smart lighting')";
    private const string LightTypes = "('lighting','smart light','light','smart bulb','bulb','rgb light','color light','smart lighting','white light','dimmer','white bulb')";
    private const string StoredColor = """
        CASE WHEN UPPER(COALESCE(S.LightColor,F.LightColor)) COLLATE Latin1_General_100_BIN2
            LIKE '#[0-9A-F][0-9A-F][0-9A-F][0-9A-F][0-9A-F][0-9A-F]'
            THEN UPPER(COALESCE(S.LightColor,F.LightColor)) ELSE '#7B48F6' END
        """;
    private const string Owned = $"""
        FROM dbo.Devices D
        JOIN dbo.Rooms R ON R.RoomID=D.RoomID
        LEFT JOIN dbo.DeviceLightingSettings S ON S.DeviceID=D.DeviceID
        LEFT JOIN dbo.LightingSettings F ON F.RoomID=R.RoomID
        WHERE R.UserID=@UserID AND {TypeSql} IN {LightTypes}
        """;

    internal async Task<LightingSnapshot> LoadAsync(int userId, CancellationToken token)
    {
        ValidateUser(userId);
        using var connection = DatabaseConnection.GetConnection();
        await connection.OpenAsync(token).ConfigureAwait(false);
        using var command = new SqlCommand($"""
            SELECT D.DeviceID, R.RoomID, R.RoomName, R.RoomType, D.DeviceName, D.IsOn, D.IsOnline,
                   COALESCE(S.Brightness, NULLIF(F.Brightness, 0), 75),
                   {StoredColor},
                   CAST(COALESCE(S.IsFavorite, F.IsFavorite, 0) AS bit),
                   CAST(CASE WHEN {TypeSql} IN {ColorTypes} THEN 1 ELSE 0 END AS bit)
            {Owned}
            ORDER BY R.RoomName, R.RoomID, D.DeviceName, D.DeviceID;
            SELECT TOP (160) H.RoomID, H.Brightness, H.RecordedAt
            FROM dbo.LightingHistory H JOIN dbo.Rooms R ON R.RoomID=H.RoomID
            WHERE R.UserID=@UserID AND (H.ActionType IS NULL OR
                  H.ActionType IN ('Power','RoomPower','AllPower','Brightness','Settings','Night','Relax'))
            ORDER BY H.RecordedAt DESC, H.HistoryID DESC;
            """, connection);
        command.Parameters.Add(Parameter("@UserID", SqlDbType.Int, userId));
        var devices = new List<LightingDevice>();
        var history = new List<LightingSample>();
        using var reader = await command.ExecuteReaderAsync(token).ConfigureAwait(false);
        while (await reader.ReadAsync(token).ConfigureAwait(false))
            devices.Add(new(reader.GetInt32(0), reader.GetInt32(1), reader.GetString(2), reader.GetString(3),
                reader.GetString(4), reader.GetBoolean(5), reader.GetBoolean(6), reader.GetInt32(7),
                reader.GetString(8), reader.GetBoolean(9), reader.GetBoolean(10)));
        await reader.NextResultAsync(token).ConfigureAwait(false);
        while (await reader.ReadAsync(token).ConfigureAwait(false))
            history.Add(new(reader.GetInt32(0), reader.GetByte(1), reader.GetDateTime(2)));
        return new(devices, history);
    }

    internal DataTable ReadActivity(int userId, int? roomId)
    {
        ValidateUser(userId);
        return DatabaseHelper.ExecuteQuery("""
            SELECT TOP (100) H.RecordedAt AS [Recorded], R.RoomName AS [Room],
                CASE WHEN H.DeviceID IS NULL THEN 'Room sample'
                     ELSE COALESCE(D.DeviceName, CONCAT('Device #', H.DeviceID)) END AS [Light],
                COALESCE(H.ActionType, 'Brightness sample') AS [Action],
                H.PreviousValue AS [Previous],
                COALESCE(H.NewValue, CONCAT(H.Brightness, '%')) AS [New]
            FROM dbo.LightingHistory H
            JOIN dbo.Rooms R ON R.RoomID=H.RoomID
            LEFT JOIN dbo.Devices D ON D.DeviceID=H.DeviceID AND D.RoomID=H.RoomID
            WHERE R.UserID=@UserID AND (@RoomID IS NULL OR H.RoomID=@RoomID)
            ORDER BY H.RecordedAt DESC, H.HistoryID DESC;
            """, Parameter("@UserID", SqlDbType.Int, userId), Parameter("@RoomID", SqlDbType.Int, roomId));
    }

    internal async Task<LightingResult> ChangeAsync(int userId, LightingChange change, CancellationToken token)
    {
        ValidateUser(userId);
        if (change.DeviceId is <= 0 || change.RoomId is <= 0 || change.Brightness is < 0 or > 100 ||
            (change.Color is { } color && !IsHexColor(color)))
            throw new ArgumentException("The lighting selection or value is invalid.");

        string action = change.Action == LightingAction.Power && change.DeviceId is null
            ? change.RoomId.HasValue ? "RoomPower" : "AllPower" : change.Action.ToString();
        using var connection = DatabaseConnection.GetConnection();
        await connection.OpenAsync(token).ConfigureAwait(false);
        using var transaction = connection.BeginTransaction(IsolationLevel.Serializable);
        using var command = new SqlCommand($"""
            SET NOCOUNT ON;
            SET XACT_ABORT ON;
            DECLARE @Result int;
            EXEC @Result=sys.sp_getapplock @Resource=@Lock, @LockMode='Exclusive',
                @LockOwner='Transaction', @LockTimeout=3000;
            IF @Result<0 THROW 50040, 'Lighting is busy.', 1;
            DECLARE @Current TABLE
            (Id int PRIMARY KEY, RoomId int, IsOn bit, Online bit, Level int, Color char(7), Favorite bit, SupportsColor bit);
            INSERT @Current
            SELECT D.DeviceID, R.RoomID, D.IsOn, D.IsOnline,
                   COALESCE(S.Brightness, NULLIF(F.Brightness,0),75),
                   {StoredColor},
                   COALESCE(S.IsFavorite,F.IsFavorite,0),
                   CASE WHEN {TypeSql} IN {ColorTypes} THEN 1 ELSE 0 END
            {Owned}
              AND (@DeviceID IS NULL OR D.DeviceID=@DeviceID)
              AND (@RoomID IS NULL OR R.RoomID=@RoomID);

            DECLARE @Next TABLE (Id int PRIMARY KEY, IsOn bit, Level int, Color char(7), Favorite bit);
            INSERT @Next
            SELECT Id,
                   CASE WHEN @Action IN ('Night','Relax') THEN 1
                        WHEN @Brightness IS NOT NULL THEN IIF(@Brightness=0,0,1)
                        ELSE COALESCE(@On,IsOn) END,
                   COALESCE(NULLIF(@Brightness,0),Level),
                   CASE WHEN SupportsColor=1 THEN COALESCE(@Color,Color) ELSE Color END,
                   CASE WHEN @Action='Favorite' THEN 1-Favorite ELSE Favorite END
            FROM @Current WHERE Online=1 AND (@Action NOT IN ('Color','Settings') OR @Color IS NULL OR SupportsColor=1)
                AND (@ExpectedPower IS NULL OR IsOn=@ExpectedPower);

            DECLARE @Eligible int = (SELECT COUNT(*) FROM @Next);
            DELETE N FROM @Next N JOIN @Current C ON C.Id=N.Id
            WHERE N.IsOn=C.IsOn AND N.Level=C.Level AND N.Color=C.Color AND N.Favorite=C.Favorite;

            UPDATE D SET IsOn=N.IsOn FROM dbo.Devices D JOIN @Next N ON N.Id=D.DeviceID
            WHERE D.IsOn<>N.IsOn;
            UPDATE S SET Brightness=N.Level, LightColor=N.Color, IsFavorite=N.Favorite, UpdatedAt=SYSDATETIME()
                FROM dbo.DeviceLightingSettings S JOIN @Next N ON N.Id=S.DeviceID;
            INSERT dbo.DeviceLightingSettings(DeviceID,Brightness,LightColor,IsFavorite)
            SELECT N.Id,N.Level,N.Color,N.Favorite FROM @Next N WHERE NOT EXISTS
                (SELECT 1 FROM dbo.DeviceLightingSettings S WHERE S.DeviceID=N.Id);

            INSERT dbo.LightingHistory(RoomID,DeviceID,Brightness,ActionType,PreviousValue,NewValue)
            SELECT C.RoomId,C.Id,IIF(N.IsOn=1,N.Level,0),@Action,
                   CONCAT(IIF(C.IsOn=1,'On','Off'),' / ',IIF(C.IsOn=1,C.Level,0),'% / ',C.Color),
                   CONCAT(IIF(N.IsOn=1,'On','Off'),' / ',IIF(N.IsOn=1,N.Level,0),'% / ',N.Color)
            FROM @Next N JOIN @Current C ON C.Id=N.Id WHERE @Action<>'Favorite';

            SELECT (SELECT COUNT(*) FROM @Current),
                   (SELECT COUNT(*) FROM @Current WHERE Online=1), @Eligible,
                   (SELECT COUNT(*) FROM @Next);
            """, connection, transaction);
        command.Parameters.AddRange(new[]
        {
            Parameter("@UserID", SqlDbType.Int, userId),
            Text("@Lock", 100, $"SmartHome.Lighting.{userId}"),
            Parameter("@DeviceID", SqlDbType.Int, change.DeviceId),
            Parameter("@RoomID", SqlDbType.Int, change.RoomId),
            Text("@Action", 32, action),
            Parameter("@On", SqlDbType.Bit, change.On),
            Parameter("@Brightness", SqlDbType.Int, change.Brightness),
            Text("@Color", 7, change.Color?.ToUpperInvariant()),
            Parameter("@ExpectedPower", SqlDbType.Bit, change.ExpectedPower)
        });
        LightingResult result;
        using (var reader = await command.ExecuteReaderAsync(token).ConfigureAwait(false))
        {
            await reader.ReadAsync(token).ConfigureAwait(false);
            result = new(reader.GetInt32(0), reader.GetInt32(1), reader.GetInt32(2), reader.GetInt32(3));
        }
        ValidateUser(userId);
        await transaction.CommitAsync(token).ConfigureAwait(false);
        return result;
    }

    private static void ValidateUser(int userId)
    {
        if (userId <= 0 || userId != UserSession.UserID)
            throw new InvalidOperationException("Sign in to control your lights.");
    }

    private static bool IsHexColor(string value) => value.Length == 7 && value[0] == '#' &&
        value.Skip(1).All(Uri.IsHexDigit);

    private static SqlParameter Parameter(string name, SqlDbType type, object? value) =>
        new(name, type) { Value = value ?? DBNull.Value };

    private static SqlParameter Text(string name, int length, string? value) =>
        new(name, SqlDbType.NVarChar, length) { Value = (object?)value ?? DBNull.Value };
}
```

### `classes/NotificationService.cs`

```csharp
using System;
using System.Data;
using Microsoft.Data.SqlClient;

namespace WinFormsApp2.classes
{
    public static class NotificationService
    {
        public static bool CreateNotification(
            int userID,
            string title,
            string message,
            string notificationType)
        {
            if (userID <= 0)
                return false;

            if (string.IsNullOrWhiteSpace(title) ||
                string.IsNullOrWhiteSpace(message) ||
                string.IsNullOrWhiteSpace(notificationType))
                return false;

            try
            {
                notificationType = notificationType.Trim();

                if (!IsNotificationEnabled(
                    userID, notificationType))
                {
                    return false;
                }

                int rows = DatabaseHelper.ExecuteNonQuery(

                    @"INSERT INTO dbo.Notifications
                      (
                          UserID,
                          Title,
                          Message,
                          NotificationType,
                          IsRead,
                          CreatedAt
                      )
                      VALUES
                      (
                          @UserID,
                          @Title,
                          @Message,
                          @NotificationType,
                          0,
                          SYSDATETIME()
                      )",

                    new SqlParameter(
                        "@UserID", userID),

                    new SqlParameter(
                        "@Title", title),

                    new SqlParameter(
                        "@Message", message),

                    new SqlParameter(
                        "@NotificationType",
                        notificationType)
                );

                return rows > 0;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(
                    "Notification Error: " + ex.Message
                );

                return false;
            }
        }

        private static bool IsNotificationEnabled(
            int userID,
            string notificationType)
        {
            string columnName;

            switch (notificationType.ToLowerInvariant())
            {
                case "security":
                    columnName = "SecurityAlerts";
                    break;

                case "device":
                case "lighting":
                    columnName = "DeviceNotifications";
                    break;

                case "automation":
                    columnName = "AutomationUpdates";
                    break;

                case "system":
                case "energy":
                    return true;

                default:
                    return false;
            }

            object? result =
                DatabaseHelper.ExecuteScalar(

                $@"SELECT {columnName}
                   FROM dbo.UserSettings
                   WHERE UserID = @UserID",

                new SqlParameter(
                    "@UserID", userID)
            );

            if (result == null ||
                result == DBNull.Value)
            {
                return false;
            }

            return Convert.ToBoolean(result);
        }

        public static int GetUnreadCount(int userID)
        {
            if (userID <= 0)
                return 0;

            object? result =
                DatabaseHelper.ExecuteScalar(

                @"SELECT COUNT(*)
                  FROM dbo.Notifications
                  WHERE UserID = @UserID
                    AND IsRead = 0",

                new SqlParameter(
                    "@UserID", userID)
            );

            return Convert.ToInt32(result);
        }
    }
}
```

### `Database/02_CreateCoreTables.sql`

```sql
USE SmartHomeDB;
GO

CREATE TABLE Users
(
    UserID INT IDENTITY(1,1) PRIMARY KEY,
    FullName NVARCHAR(100) NOT NULL,
    Email NVARCHAR(150) NOT NULL UNIQUE,
    PasswordHash NVARCHAR(255) NOT NULL,
    CreatedAt DATETIME2 DEFAULT SYSDATETIME()
);
GO

CREATE TABLE Rooms
(
    RoomID INT IDENTITY(1,1) PRIMARY KEY,
    UserID INT NOT NULL,
    RoomName NVARCHAR(100) NOT NULL,
    RoomType NVARCHAR(50),
    CreatedAt DATETIME2 DEFAULT SYSDATETIME(),

    FOREIGN KEY (UserID)
        REFERENCES Users(UserID)
);
GO

CREATE TABLE Devices
(
    DeviceID INT IDENTITY(1,1) PRIMARY KEY,
    RoomID INT NOT NULL,
    DeviceName NVARCHAR(100) NOT NULL,
    DeviceType NVARCHAR(50) NOT NULL,
    IsOn BIT NOT NULL DEFAULT 0,
    CreatedAt DATETIME2 DEFAULT SYSDATETIME(),

    FOREIGN KEY (RoomID)
        REFERENCES Rooms(RoomID)
);
GO

SELECT name FROM sys.tables;
```

### `Database/05_CreateUserSettings.sql`

```sql
USE SmartHomeDB;
GO

CREATE TABLE dbo.UserSettings
(
    UserID INT PRIMARY KEY,

    TwoFactorEnabled BIT NOT NULL DEFAULT 0,

    SecurityAlerts BIT NOT NULL DEFAULT 1,

    DeviceNotifications BIT NOT NULL DEFAULT 1,

    AutomationUpdates BIT NOT NULL DEFAULT 1,

    Theme NVARCHAR(20) NOT NULL DEFAULT 'Dark',

    Language NVARCHAR(20) NOT NULL DEFAULT 'English',

    UpdatedAt DATETIME2 NOT NULL DEFAULT SYSDATETIME(),

    CONSTRAINT FK_UserSettings_Users
        FOREIGN KEY (UserID)
        REFERENCES dbo.Users(UserID)
        ON DELETE CASCADE
);
GO

-- Create settings for existing users
INSERT INTO dbo.UserSettings (UserID)
SELECT UserID
FROM dbo.Users;

-- Display settings
SELECT * FROM dbo.UserSettings;
```

### `Database/07_UpdateDevicesTable.sql`

```sql
USE SmartHomeDB;
GO

ALTER TABLE dbo.Devices
ADD
    ConnectionType NVARCHAR(50) NOT NULL
        CONSTRAINT DF_Devices_ConnectionType
        DEFAULT ('Wi-Fi'),

    IsOnline BIT NOT NULL
        CONSTRAINT DF_Devices_IsOnline
        DEFAULT (0);
GO

-- Update existing sample devices
UPDATE dbo.Devices
SET IsOnline = 1;

GO

SELECT * FROM dbo.Devices;
```

### `Database/14_CreateEnergyReadings.sql`

```sql
USE SmartHomeDB;
GO

IF OBJECT_ID('dbo.EnergyReadings', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.EnergyReadings
    (
        ReadingID INT IDENTITY(1,1)
            PRIMARY KEY,

        DeviceID INT NOT NULL,

        ReadingTime DATETIME2 NOT NULL
            DEFAULT SYSDATETIME(),

        EnergyKWh DECIMAL(12,4) NOT NULL,

        CONSTRAINT FK_EnergyReadings_Devices
            FOREIGN KEY (DeviceID)
            REFERENCES dbo.Devices(DeviceID),

        CONSTRAINT CK_EnergyReadings_Energy
            CHECK (EnergyKWh >= 0)
    );
END;
GO

SELECT * FROM dbo.EnergyReadings;
```

### `Database/27_CreateNotifications.sql`

```sql
USE SmartHomeDB;
GO

IF OBJECT_ID('dbo.Notifications', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Notifications
    (
        NotificationID INT IDENTITY(1,1)
            PRIMARY KEY,

        UserID INT NOT NULL,

        Title NVARCHAR(100) NOT NULL,

        Message NVARCHAR(500) NOT NULL,

        NotificationType NVARCHAR(50) NOT NULL,

        IsRead BIT NOT NULL
            DEFAULT (0),

        CreatedAt DATETIME2 NOT NULL
            DEFAULT SYSDATETIME(),

        CONSTRAINT FK_Notifications_Users
            FOREIGN KEY (UserID)
            REFERENCES dbo.Users(UserID)
    );
END;
GO

SELECT * FROM dbo.Notifications;
```

### `Database/32_CompleteLightingModule.sql`

```sql
USE SmartHomeDB;
GO
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.DeviceLightingSettings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.DeviceLightingSettings
    (
        DeviceID int NOT NULL CONSTRAINT PK_DeviceLightingSettings PRIMARY KEY,
        Brightness tinyint NOT NULL CONSTRAINT DF_DeviceLighting_Brightness DEFAULT (75),
        LightColor char(7) NOT NULL CONSTRAINT DF_DeviceLighting_Color DEFAULT ('#7B48F6'),
        IsFavorite bit NOT NULL CONSTRAINT DF_DeviceLighting_Favorite DEFAULT (0),
        UpdatedAt datetime2(7) NOT NULL CONSTRAINT DF_DeviceLighting_Updated DEFAULT (SYSDATETIME()),
        CONSTRAINT FK_DeviceLighting_Devices FOREIGN KEY (DeviceID)
            REFERENCES dbo.Devices(DeviceID) ON DELETE CASCADE,
        CONSTRAINT CK_DeviceLighting_Brightness CHECK (Brightness BETWEEN 1 AND 100),
        CONSTRAINT CK_DeviceLighting_Color CHECK
            (LightColor COLLATE Latin1_General_100_BIN2 LIKE '#[0-9A-F][0-9A-F][0-9A-F][0-9A-F][0-9A-F][0-9A-F]')
    );
END;

IF COL_LENGTH('dbo.LightingHistory', 'DeviceID') IS NULL
    ALTER TABLE dbo.LightingHistory ADD DeviceID int NULL;
IF COL_LENGTH('dbo.LightingHistory', 'ActionType') IS NULL
    ALTER TABLE dbo.LightingHistory ADD ActionType nvarchar(32) NULL;
IF COL_LENGTH('dbo.LightingHistory', 'PreviousValue') IS NULL
    ALTER TABLE dbo.LightingHistory ADD PreviousValue nvarchar(100) NULL;
IF COL_LENGTH('dbo.LightingHistory', 'NewValue') IS NULL
    ALTER TABLE dbo.LightingHistory ADD NewValue nvarchar(100) NULL;

-- The DeviceID is an audit snapshot. Device deletion keeps its room's history.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID('dbo.LightingHistory')
               AND name = 'IX_LightingHistory_Room_Recorded')
    EXEC(N'CREATE INDEX IX_LightingHistory_Room_Recorded
           ON dbo.LightingHistory(RoomID, RecordedAt DESC, HistoryID DESC)
           INCLUDE (DeviceID, Brightness, ActionType, PreviousValue, NewValue)');

COMMIT TRANSACTION;
GO
```
