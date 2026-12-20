using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using StoreFlow.Application.Abstractions;
using StoreFlow.Application.Common;
using StoreFlow.Application.Settings;
using StoreFlow.Application.Setup;
using StoreFlow.Desktop.Composition;
using StoreFlow.Desktop.ViewModels;
using StoreFlow.Desktop.Views;
using StoreFlow.Infrastructure;
using StoreFlow.Infrastructure.Persistence;
using StoreFlow.Infrastructure.Theming;

namespace StoreFlow.Desktop.Tests;

/// <summary>
/// The sign-in window is the only way into the shell. These tests start the real application on an
/// empty data folder of its own and answer its windows the way a person would.
/// </summary>
/// <remarks>
/// WPF allows one application per process and these tests need the real one, so each runs itself
/// again in a process of its own, as <see cref="XamlLoadingTests"/> does.
/// </remarks>
public sealed class StartupSignInTests
{
    private const string ChildFlag = "STOREFLOW_STARTUP_TEST_CHILD";
    private const string OutcomeFile = "startup-outcome.txt";
    private const string Password = "StoreFlow!2026";

    [Fact]
    public async Task Closing_the_sign_in_window_does_not_open_the_shell()
    {
        await ExpectAsync(
            nameof(Closing_the_sign_in_window_does_not_open_the_shell),
            shopIsSetUp: true,
            signIn: false);
    }

    [Fact]
    public async Task Closing_the_first_run_wizard_does_not_open_the_shell()
    {
        await ExpectAsync(
            nameof(Closing_the_first_run_wizard_does_not_open_the_shell),
            shopIsSetUp: false,
            signIn: false);
    }

    [Fact]
    public async Task Signing_in_opens_the_shell()
    {
        await ExpectAsync(nameof(Signing_in_opens_the_shell), shopIsSetUp: true, signIn: true);
    }

    private static async Task ExpectAsync(string test, bool shopIsSetUp, bool signIn)
    {
        if (Environment.GetEnvironmentVariable(ChildFlag) == "1")
        {
            if (shopIsSetUp)
            {
                await SetUpShopAsync();
            }

            TestHost.RunOnStaThread(() => StartTheApplication(signIn));
            return;
        }

        string home = Path.Combine(Path.GetTempPath(), "storeflow-startup-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(home);

        try
        {
            string output = await RunInOwnProcessAsync(test, home);
            string outcome = Path.Combine(home, OutcomeFile);

            File.Exists(outcome).ShouldBeTrue(output);
            (await File.ReadAllTextAsync(outcome)).ShouldBe(signIn ? "shell" : "no shell", output);
        }
        finally
        {
            try
            {
                Directory.Delete(home, recursive: true);
            }
            catch (IOException)
            {
                // A file the child has not quite let go of is not what this test is about.
            }
        }
    }

    private static async Task SetUpShopAsync()
    {
        var paths = new AppPaths();
        paths.EnsureCreated();

        var services = new ServiceCollection();
        services.AddStoreFlowServices(paths, BuiltInThemes.Light);

        await using ServiceProvider provider = services.BuildServiceProvider();
        await provider.GetRequiredService<DatabaseInitializer>().InitializeAsync();

        Result result = await provider
            .GetRequiredService<ICommandHandler<CompleteSetupCommand, Result>>()
            .HandleAsync(
                new CompleteSetupCommand(
                    "owner",
                    Password,
                    "Owner",
                    new StoreDetails("Shop", null, null, null, null, null),
                    StoreSettings.Defaults),
                CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
    }

    private static void StartTheApplication(bool signIn)
    {
        var app = new App();
        app.InitializeComponent();

        bool shellShown = false;
        bool timedOut = false;

        // Each window is answered after it has finished loading, so that its own handlers are in
        // place before anything happens to it.
        EventManager.RegisterClassHandler(
            typeof(Window),
            FrameworkElement.LoadedEvent,
            new RoutedEventHandler((sender, _) =>
            {
                var window = (Window)sender;

                window.Dispatcher.BeginInvoke(() =>
                {
                    switch (window)
                    {
                        case MainWindow:
                            shellShown = true;
                            app.Shutdown();
                            break;

                        case LoginWindow when signIn:
                            var viewModel = (LoginViewModel)window.DataContext;
                            viewModel.Username = "owner";
                            viewModel.Password = Password;
                            viewModel.SignInCommand.Execute(null);
                            break;

                        case LoginWindow or FirstRunWindow:
                            window.Close();
                            break;
                    }
                });
            }));

        var watchdog = new DispatcherTimer { Interval = TimeSpan.FromSeconds(60) };
        watchdog.Tick += (_, _) =>
        {
            timedOut = true;
            app.Shutdown();
        };
        watchdog.Start();

        app.Run();
        watchdog.Stop();

        timedOut.ShouldBeFalse("The application was still running after a minute.");

        File.WriteAllText(
            Path.Combine(new AppPaths().RootDirectory, OutcomeFile),
            shellShown ? "shell" : "no shell");
    }

    private static async Task<string> RunInOwnProcessAsync(string test, string home)
    {
        string dotnetRoot = Environment.GetEnvironmentVariable("DOTNET_ROOT")
            ?? throw new InvalidOperationException("DOTNET_ROOT must identify the .NET installation.");

        var start = new ProcessStartInfo(Path.Combine(dotnetRoot, "dotnet.exe"))
        {
            WorkingDirectory = FindRoot().FullName,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };

        foreach (string argument in new[]
        {
            "test",
            Path.Combine("tests", "StoreFlow.Desktop.Tests", "StoreFlow.Desktop.Tests.csproj"),
            "--configuration",
            Configuration,
            "--no-build",
            "--nologo",
            "--filter",
            "FullyQualifiedName~StartupSignInTests." + test,
        })
        {
            start.ArgumentList.Add(argument);
        }

        start.Environment[ChildFlag] = "1";
        start.Environment[AppPaths.RootOverrideVariable] = home;

        using Process process = Process.Start(start)
            ?? throw new InvalidOperationException("Could not start the start-up test process.");

        Task<string> output = process.StandardOutput.ReadToEndAsync();
        Task<string> error = process.StandardError.ReadToEndAsync();

        // A start-up failure is reported in a message box, which would wait for a click for ever.
        using var limit = new CancellationTokenSource(TimeSpan.FromMinutes(3));

        try
        {
            await process.WaitForExitAsync(limit.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw;
        }

        string report = await output + await error;
        process.ExitCode.ShouldBe(0, report);

        return report;
    }

#if DEBUG
    private const string Configuration = "Debug";
#else
    private const string Configuration = "Release";
#endif

    private static DirectoryInfo FindRoot()
    {
        DirectoryInfo? root = new(AppContext.BaseDirectory);

        while (root is not null && !File.Exists(Path.Combine(root.FullName, "StoreFlow.sln")))
        {
            root = root.Parent;
        }

        return root ?? throw new DirectoryNotFoundException("Could not find StoreFlow.sln.");
    }
}
