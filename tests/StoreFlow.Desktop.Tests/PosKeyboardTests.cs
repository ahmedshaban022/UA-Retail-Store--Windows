using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using Shouldly;
using StoreFlow.Desktop.ViewModels;

namespace StoreFlow.Desktop.Tests;

/// <summary>
/// The till is worked from the keyboard: the scanner types into the scan box, and a handful of keys
/// finish the sale. These tests read the real <c>PosView.xaml</c>, so a key that is dropped from the
/// view, or that names a command the till no longer has, turns the suite red.
/// </summary>
public sealed class PosKeyboardTests
{
    private static readonly (Key Key, string Command)[] Expected =
    [
        (Key.F2, "ChooseCashCommand"),
        (Key.F3, "ChooseCardCommand"),
        (Key.F4, "ChooseOtherCommand"),
        (Key.F9, "HoldCartCommand"),
        (Key.F12, "ConfirmSaleCommand"),
    ];

    [Fact]
    public void The_till_binds_its_keys_to_commands_the_till_has()
    {
        List<(string Key, string Command)> bindings = ReadBindings();

        foreach ((Key key, string command) in Expected)
        {
            bindings.ShouldContain((key.ToString(), command));

            typeof(PosViewModel).GetProperty(command).ShouldNotBeNull($"{command} is not a command of the till.");
        }

        bindings.Count.ShouldBe(Expected.Length, "A key was added without a test saying what it does.");
    }

    [Fact]
    public void No_key_empties_the_cart()
    {
        // Clearing the cart does not ask first, so it is reachable only by a deliberate click.
        ReadBindings().ShouldNotContain(binding => binding.Command.Contains("Clear", StringComparison.Ordinal));
    }

    [Fact]
    public void The_keys_reach_the_commands_of_the_view_model_the_view_is_given()
    {
        string xaml = ReadInputBindingsXaml();
        var viewModel = new StubTill();
        var resolved = new List<(Key Key, ICommand? Command)>();

        TestHost.RunOnStaThread(() =>
        {
            // The same markup the view carries, parsed the way the view is, with the view model
            // arriving afterwards as it does when the shell hands the page its data.
            var control = (UserControl)XamlReader.Parse(
                "<UserControl xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\">"
                + xaml
                + "</UserControl>");

            control.DataContext = viewModel;

            // WPF leaves a binding on an input binding unattached until its element is shown, so
            // the page is put in a window, as the shell does, before the keys are read.
            var window = new Window { Content = control, ShowActivated = false, Width = 10, Height = 10 };

            try
            {
                window.Show();

                foreach (KeyBinding binding in control.InputBindings.OfType<KeyBinding>())
                {
                    resolved.Add((binding.Key, binding.Command));
                }
            }
            finally
            {
                window.Close();
            }
        });

        resolved.Count.ShouldBe(Expected.Length);

        foreach ((Key key, string command) in Expected)
        {
            ICommand? bound = resolved.Single(entry => entry.Key == key).Command;

            bound.ShouldNotBeNull($"{key} is bound to nothing once the view has its data.");
            bound.ShouldBeSameAs(viewModel.Commands[command]);
        }
    }

    private static List<(string Key, string Command)> ReadBindings() =>
        Regex.Matches(
                ReadInputBindingsXaml(),
                "<KeyBinding\\s+Key=\"(?<key>\\w+)\"\\s+Command=\"\\{Binding\\s+(?<command>\\w+)\\}\"")
            .Select(match => (match.Groups["key"].Value, match.Groups["command"].Value))
            .ToList();

    private static string ReadInputBindingsXaml()
    {
        string xaml = File.ReadAllText(Path.Combine(FindRoot(), "src", "StoreFlow.Desktop", "Views", "PosView.xaml"));

        Match block = Regex.Match(
            xaml,
            "<UserControl\\.InputBindings>.*?</UserControl\\.InputBindings>",
            RegexOptions.Singleline);

        block.Success.ShouldBeTrue("PosView.xaml has no InputBindings.");

        return block.Value;
    }

    private static string FindRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "StoreFlow.sln")))
        {
            directory = directory.Parent;
        }

        directory.ShouldNotBeNull("The repository root was not found, so the till's XAML could not be read.");

        return directory.FullName;
    }

    /// <summary>A stand-in for the till's view model that carries the commands the keys are bound to.</summary>
    private sealed class StubTill
    {
        public StubTill()
        {
            foreach ((Key _, string command) in Expected)
            {
                Commands[command] = new NoOpCommand();
            }
        }

        public Dictionary<string, ICommand> Commands { get; } = [];

        public ICommand ChooseCashCommand => Commands[nameof(ChooseCashCommand)];

        public ICommand ChooseCardCommand => Commands[nameof(ChooseCardCommand)];

        public ICommand ChooseOtherCommand => Commands[nameof(ChooseOtherCommand)];

        public ICommand HoldCartCommand => Commands[nameof(HoldCartCommand)];

        public ICommand ConfirmSaleCommand => Commands[nameof(ConfirmSaleCommand)];
    }

    private sealed class NoOpCommand : ICommand
    {
        public event EventHandler? CanExecuteChanged
        {
            add { }
            remove { }
        }

        public bool CanExecute(object? parameter) => true;

        public void Execute(object? parameter)
        {
        }
    }
}
