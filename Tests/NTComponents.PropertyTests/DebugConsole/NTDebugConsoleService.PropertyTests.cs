using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NTComponents.DebugConsole;
using System.Security.Claims;

namespace NTComponents.PropertyTests.DebugConsole;

public class NTDebugConsoleService_PropertyTests {
    [Fact]
    public void AnyWritesAndChanges_KeepTheLastEntriesSinceTheConsoleWasEmptied() {
        // 0 clears, 1 disables, 2 enables, and anything else writes a line
        Gen.Select(Gen.Int[1, 4], Gen.Int[0, 12].Array[0, 40]).Sample((maxEntries, steps) => {
            // Arrange
            using var console = Create(new() { MaxEntries = maxEntries });
            console.SetEnabled(true);
            var enabled = true;
            var written = new List<string>();

            for (var index = 0; index < steps.Length; index++) {
                // Act, on the console and on the model
                switch (steps[index]) {
                    case 0:
                        console.Clear();
                        written.Clear();
                        break;
                    case 1:
                        console.SetEnabled(enabled = false);
                        written.Clear();
                        break;
                    case 2:
                        console.SetEnabled(enabled = true);
                        break;
                    default:
                        console.Write(LogLevel.Information, $"Line {index}");
                        if (enabled) {
                            written.Add($"Line {index}");
                        }
                        break;
                }

                // Assert
                console.Entries.Select(entry => entry.Message).Should().Equal(written.TakeLast(maxEntries));
            }
        });
    }

    [Fact]
    public void WritesFromSeveralThreads_KeepEachThreadsLinesInOrder() {
        Gen.Select(Gen.Int[1, 200], Gen.Int[500, 2000], Gen.Int[2, 4]).Sample((maxEntries, lines, threads) => {
            // Arrange
            using var console = Create(new() { MaxEntries = maxEntries });
            console.SetEnabled(true);

            // Act
            using var together = new Barrier(threads);
            var writers = Enumerable.Range(0, threads).Select(thread => new Thread(() => {
                together.SignalAndWait();
                for (var line = 0; line < lines; line++) {
                    console.Write(LogLevel.Information, line.ToString(), thread.ToString());
                }
            })).ToList();
            writers.ForEach(writer => writer.Start());
            writers.ForEach(writer => writer.Join());

            // Assert
            console.Entries.Should().HaveCount(Math.Min(maxEntries, lines * threads));
            foreach (var thread in console.Entries.GroupBy(entry => entry.Category)) {
                thread.Select(entry => int.Parse(entry.Message)).Should().Equal(Enumerable.Range(0, lines).TakeLast(thread.Count()));
            }
        });
    }

    [Fact]
    public void SignInStatesFinishingInAnyOrder_LeaveTheLastOneInCharge() {
        Gen.Bool.Array[1, 5].SelectMany(allowed => Gen.Shuffle(Enumerable.Range(0, allowed.Length).ToArray()).Select(order => (allowed, order))).Sample((allowed, order) => {
            // Arrange
            var states = allowed.Select(_ => new TaskCompletionSource<AuthenticationState>()).ToArray();
            var provider = new Users(states[0].Task);
            using var console = Create(new() { Authorize = state => state.User.Identity!.Name == "admin" });
            console.StartAuthorization(provider);
            foreach (var state in states.Skip(1)) {
                provider.Announce(state.Task);
            }

            // Act
            foreach (var index in order) {
                states[index].SetResult(new(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, allowed[index] ? "admin" : "guest")]))));
            }

            // Assert
            console.IsEnabled.Should().Be(allowed[^1]);
        });
    }

    private static NTDebugConsoleService Create(NTDebugConsoleOptions options) => new(options, new(singleSession: false), new ServiceCollection().BuildServiceProvider());

    private sealed class Users(Task<AuthenticationState> _first) : AuthenticationStateProvider {
        public void Announce(Task<AuthenticationState> state) => NotifyAuthenticationStateChanged(state);

        public override Task<AuthenticationState> GetAuthenticationStateAsync() => _first;
    }
}
