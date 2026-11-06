# Visual Studio owner and friend workflow — verification in progress

The same `CZone.sln` works with the existing CLI/VS Code path and is now accompanied by **`CZone.slnLaunch` → `CZone local`**. It starts Identity, Inventory, Orders and Web in that order, with debugging enabled for all four. The database setup utility and integration executable are excluded. It contains relative project paths/actions only, with no secrets or migration/reset commands.

On 1 November 2026, discovery found **Visual Studio Community 2026, 18.11.12324.101**, with the ASP.NET and web development workload. Its own **MSBuild 18.11 toolchain** completed locked NuGet restore and a Debug solution build successfully. This is build-tool evidence, **not an IDE F5/debug/stop pass**. Windows UI automation could not connect to its native pipe, so interactive execution remains pending.

**Owner-reported IDE result, 1 November:** selecting **CZone local** launched all four services in four terminals and sign-in worked. Order creation paused with `TaskCanceledException` in Inventory's reservation save. After continuing, the owner confirmed that the original order became **Confirmed**. This is manual launch/sign-in/recovery evidence; deliberate breakpoint hits, explicit health checks and IDE shutdown are still unverified. It supersedes the earlier installation/build-only checkpoint above.

**Subsequent owner breakpoint report:** the owner reached the second breakpoint and, after continuing, saw `TaskCanceledException` in `DatabaseHealthCheck.CheckHealthAsync`. The owner then explained that the pause had been too long. Record the MVC/API breakpoint exercise as owner-reported hits; final page/health recovery, Ctrl+F5 and shutdown still need confirmation. The background health publisher runs every five seconds with a three-second budget, so a debugger pause can expire its cancellation token. This is separate from the 800ms checkout attempt. No timeout or exception-handling code was changed.

The four existing `https` project profiles use Development and explicitly set `CZONE_TEST_PROFILE=false`, avoiding an inherited test-mode variable. They use the owner's normal development configuration, not TestDb. No browser is launched automatically.

| Project | URL |
| --- | --- |
| Identity API | https://localhost:7101 |
| Inventory API | https://localhost:7102 |
| Orders API | https://localhost:7103 |
| MVC Web | https://localhost:7100 |

## First setup

Use [START-HERE.md](../START-HERE.md) for the guarded setup entry point and its current acceptance limits. `Setup-CZone.ps1 -ForVisualStudio` inspects by default; `-Initialize` is explicit and refuses incomplete recovery state. The existing owner setup does not need reinitialization just to test the IDE.

Use compatible Visual Studio 2026 with the **ASP.NET and web development** workload, the exact SDK selected by `global.json` (currently 10.0.403), trusted development HTTPS, and the configured local SQL Server. The current tested SQL path is the default native instance on IPv4 loopback port 1433 with strict certificate validation. A named-instance/fresh-machine setup is not yet promised.

The owner's environment is already initialized; do not reinitialize it to try this profile. Before IDE startup, stop script-owned apps using the normal `Stop-CZone.ps1` path. Do not run script and IDE instances on the same ports. A fresh friend will need the documented bootstrap/setup prerequisites first; the new shared profile alone does not create their databases or private configuration.

The development SQL logins passed strict TLS/isolation again before this guide was prepared. Do not interpret that configured-machine result as a clean-recipient test.

## Run and debug — manual acceptance still needed

1. Open `CZone.sln` in Visual Studio. Allow the existing projects to load and restore. Select **Debug / Any CPU** and **CZone local** in the launch-profile selector.
2. If the profile is absent, use the solution's **Configure Startup Projects** page. Confirm the shared profile and four Start actions. If the feature is hidden, check the installed IDE's Preview Features options for **Enable Multi-Project Launch Profiles**. Do not add setup/test executables as startup services.
3. Build the solution, then press **F5**. Wait for all four app processes to start. Their `/health/live` and `/health/ready` routes should return 200; check the API URLs individually if Web reports an unavailable service.
4. Open **https://localhost:7100** manually. Sign in with an existing local staff account. Retrieve initial demo credentials privately with `scripts/Show-DemoAccess.ps1`; changed passwords require account recovery, as before. Do not paste passwords or key files into shared evidence.
5. Follow the **Two-breakpoint exercise** below while signed in as Admin/Cashier. It uses Order history and requires no new order or payment.
6. Use **Shift+F5 / Debug → Stop Debugging**. Verify all four IDE-launched processes exit and the four ports stop listening. Closing the browser does not stop the apps. The scripts have no ownership record for IDE-launched processes and must not be used to claim those processes stopped.
7. Separately test **Ctrl+F5 / Start Without Debugging**, then record how the installed launch provider exposes stopping those processes. If they have console windows, use Ctrl+C in each. Verify all four ports/processes exit. This no-debug shutdown route remains unverified; do not leave processes running merely because Visual Studio has stopped debugging.

Opening the IDE starts no Docker stack. Monitoring setup remains separate and ordinary app startup continues to work without Docker. The selected project launch order also does not guarantee readiness; wait for health before testing the UI.

## Two-breakpoint exercise, step by step

A breakpoint is a red dot that tells Visual Studio to pause before running a selected line. Both files below are named `OrdersController.cs`; choose them from the specified project in **Solution Explorer**.

1. Expand **CZone.Web → Controllers → OrdersController.cs**. Find the `Index` method near the top. Click the line beginning `var query = model.PageUrl(...)` (currently line 16), then press **F9**. A red dot should appear in the left margin. Clicking that margin also toggles the breakpoint.
2. Expand **CZone.Orders.Api → Controllers → OrdersController.cs**. Find `List` near the top. Click the executable line beginning `=> Ok(await history.ListAsync(...)` (currently line 19), then press **F9**. Expect another red dot. Choose the statement rather than a brace, attribute or method declaration.
3. If the apps are stopped, select **CZone local** and press **F5** to start them. If they are already running, leave them running. If Visual Studio is paused, **F5** means **Continue**. Sign in as Admin/Cashier and click **Order history** in the browser, or reload it if already open.
4. Visual Studio should pause on the Web line, marked with a yellow execution arrow/highlight. That is the **first hit**. Press **F5** promptly to continue.
5. It should next pause on the API's `List` line. That is the **second hit**, showing that the MVC page called the separate Orders API. Press **F5** again to finish the page request. An empty history list is fine for this read-only exercise.
6. Return to each marked line and press **F9** to remove its red dot when done. Use **Shift+F5** to stop debugging and check that all four services exit.

Line numbers may move; the method names/statements are the stable way to find the lines. A hollow breakpoint or warning can mean it is disabled or has not bound to executable code; hover over it and record the message. Long pauses can expire the normal five-second MVC API timeout. If that happens, continue, remove the dots and reload the page. HTTP calls cross process boundaries; F11 is not a substitute for setting the second process's breakpoint. Microsoft's [breakpoint introduction](https://learn.microsoft.com/en-us/visualstudio/debugger/get-started-with-breakpoints?view=visualstudio) and [breakpoint guide](https://learn.microsoft.com/en-us/visualstudio/debugger/using-breakpoints?view=visualstudio) explain the debugger controls.

An exception in **`DatabaseHealthCheck.cs`** after a pause is from the separate database readiness probe. Its periodic publisher has a **three-second timeout**. Continue execution, remove the exercise breakpoints and let the services run normally before checking readiness again. If needed, open `https://localhost:7101/health/ready`, `https://localhost:7102/health/ready` and `https://localhost:7103/health/ready`; each should report Healthy while unpaused. A continued failure while freely running requires investigation. This probe reads the service's schema; it does not create an order, change stock or record payment.

## Checkout cancellation shown by the debugger

Orders saves a checkout durably before attempting an immediate workflow pass. That pass has an **800 ms budget**, helping it return the persisted status within the two-second acceptance target. If the pass is cancelled, its downstream Inventory request can also be cancelled while EF is saving. `TaskCanceledException` at that point is consistent with this path; the stack trace alone does not establish its exact cause. Cold startup, slower debugging and user pauses can make it more visible. The background Orders worker remains responsible for unfinished intent.

Visual Studio can pause on a thrown exception before it is handled, or when ASP.NET rather than application code handles it. A debugger exception popup alone is therefore not proof that the application crashed. The owner's original order subsequently became Confirmed after continuing, supporting the expected cancellation/recovery interpretation in this instance. No time-budget, transaction, retry or exception-handling code was changed for this report.

When this expected cancellation appears, use **F5 / Continue**, keep all four services running, wait about 30 seconds and inspect the **original order**. Do not submit a fresh order to recover an uncertain response. If it remains Pending, fails, the browser shows an error or a process exits, record that result; do not dismiss it as a debugger setting issue.

If repeated stops on this verified cancellation obstruct the exercise, open **Debug → Windows → Exception Settings** and search for the exact type **`System.Threading.Tasks.TaskCanceledException`**. If its **Break When Thrown** checkbox is selected, clear that specific checkbox. With Just My Code, **Continue When Unhandled in User Code** may also be available for that specific type when framework handling is what triggers the pause. These options affect debugger pauses, not runtime exception handling. Leave other exception categories and genuinely unhandled failures enabled. See Microsoft's [exception-settings documentation](https://learn.microsoft.com/en-us/visualstudio/debugger/managing-exceptions-with-the-debugger?view=visualstudio).

## Evidence still required

4 November owner update: the earlier `20261101-184009-59c212d0` ZIP passed START-HERE on a different PC with fresh CZone setup. The owner explicitly confirms sign-in, a Confirmed order, stopping all four services and restarting with unchanged credentials/saved data all worked. Those actions are owner-reported passes for that archive. Exact versions, shutdown mechanism, explicit health responses and breakpoint/Ctrl+F5 details are not inferred; the newer UI-cleanup package remains a separate artifact to launch-check.

- Explicit IDE restore/build result and all four live/ready responses. Profile recognition, launch of four services and sign-in are now owner-reported passes.
- Owner reported reaching the second MVC/API breakpoint; final page/health recovery and IDE-owned shutdown remain pending. Independent debugger observation and extended stepping were not performed.
- Ctrl+F5 startup and actual stopping of all processes.
- Tool-version details and remaining debugger/no-debug acceptance on the reported fresh PC; a recipient launch of the current updated UI archive. Fresh setup/sign-in/order/all-service shutdown/data-preserving restart of the earlier ZIP are now reported passed.

Record the exact IDE/workload/SDK versions, actions, errors and final process state in progress.md. A CLI/MSBuild pass or an installed IDE cannot fill these checkboxes. Continue to use the tested PowerShell launcher and VS Code attach workflow while this acceptance is pending.

The shared JSON format and profile selector follow Microsoft's [multi-project launch profile documentation](https://learn.microsoft.com/en-us/visualstudio/ide/how-to-set-multiple-startup-projects?view=visualstudio). No framework downgrade, migration or private-state export is part of this launch-profile change.
