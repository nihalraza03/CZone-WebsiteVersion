# Visual Studio guide

Set up the computer with [START-HERE.md](../START-HERE.md) first.

## Start and stop

The **CZone local** profile starts all four apps:

| App | Address |
| --- | --- |
| Website | https://localhost:7100 |
| Identity API | https://localhost:7101 |
| Inventory API | https://localhost:7102 |
| Orders API | https://localhost:7103 |

| To | Do this |
| --- | --- |
| Start with debugging | Press **F5** |
| Start without debugging | Press **Ctrl+F5** |
| Stop after F5 | Press **Shift+F5** |
| Stop after Ctrl+F5 | Press **Ctrl+C** in each of the four black windows |

Open the website yourself after starting. Closing the browser does not stop the apps.

To check that everything stopped, run this. No output means the ports are free:

```powershell
Get-NetTCPConnection -State Listen -ErrorAction SilentlyContinue | Where-Object { $_.LocalPort -in 7100..7103 } | Select-Object LocalPort,OwningProcess
```

`Stop-CZone.ps1` only stops apps started by `Start-CZone.ps1`, not by Visual Studio. Visual Studio does not turn on Docker monitoring; see [Turn on Docker monitoring](monitoring-setup.md).

### If CZone local is missing

Turn on **Enable Multi-Project Launch Profiles** in Visual Studio's Options, under Preview Features. Or right-click the solution, choose **Configure Startup Projects → Multiple startup projects**, and set Identity, Inventory, Orders and Web to **Start**. Leave the other projects on **None**. See [Microsoft's guide](https://learn.microsoft.com/en-us/visualstudio/ide/how-to-set-multiple-startup-projects?view=visualstudio).

## See one request cross two services

A breakpoint pauses the program at a chosen line. This shows the website calling the separate Orders API.

1. In **CZone.Web → Controllers → OrdersController.cs**, find `Index`. Click the line starting `var query = model.PageUrl(...)` and press **F9**. A red dot appears.
2. In **CZone.Orders.Api → Controllers → OrdersController.cs**, find `List`. Click the line starting `=> Ok(await history.ListAsync(...)` and press **F9**.
3. Press **F5** to start, sign in as `admin` and open **Order history**.
4. Visual Studio pauses in the website first. Press **F5** to continue.
5. It pauses again in the Orders API. Press **F5** to finish loading the page.
6. Click each marked line and press **F9** to remove the dots.

Do not pause for long. The website waits about five seconds for an API, so a long pause can show an error. Continue and reload the page. F11 does not step from one app into another.

## If Visual Studio pauses on TaskCanceledException

This means some work ran out of time and was cancelled. It is not always a crash.

- **During checkout:** CZone saves the order, then tries to finish it straight away for up to 800 ms. If that runs out, a background worker finishes it. Press **F5** to continue, wait about 30 seconds and open the **original order**. Do not place it again.
- **In `DatabaseHealthCheck.cs`:** CZone handles this and reports the database as "not ready" until the next check, a few seconds later.

If the pauses get in the way, open **Debug → Windows → Exception Settings**, search for `System.Threading.Tasks.TaskCanceledException` and clear its **Break When Thrown** box. If an order stays Pending or an app closes, that is a real problem.
