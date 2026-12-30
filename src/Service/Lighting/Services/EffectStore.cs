// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.Common.Lighting;
using ChromaConnect.Common.Protos.Effects;
using ChromaConnect.Service.Data;
using Google.Protobuf;
using Microsoft.EntityFrameworkCore;

namespace ChromaConnect.Service.Lighting.Services;

/// <summary>
/// Holds the effect that is running and remembers it between starts.
/// </summary>
public sealed class EffectStore : IDisposable
{
    private const string Module = "Effects";
    private const string Name = "Current";

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly SemaphoreSlim _saveLock = new(1, 1);
    private volatile Effect _current = EffectRenderer.Default;

    /// <summary>
    /// The effect that is running. Treat it as read only.
    /// </summary>
    public Effect Current => _current;

    /// <summary>
    /// Occurs when the effect changes.
    /// </summary>
    public event Action? Changed;

    /// <summary>
    /// Creates a <see cref="EffectStore"/> instance.
    /// </summary>
    /// <param name="scopeFactory">The <see cref="IServiceScopeFactory"/>.</param>
    public EffectStore(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _saveLock.Dispose();
    }

    /// <summary>
    /// Loads the effect that was used last.
    /// </summary>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <returns>A <see cref="Task"/>.</returns>
    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();

        var value = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Settings
            .Where(s => s.Module == Module && s.Name == Name)
            .Select(s => s.StringValue)
            .FirstOrDefaultAsync(cancellationToken);

        if (value == null)
        {
            return;
        }

        try
        {
            _current = EffectRenderer.Normalize(Effect.Parser.ParseJson(value));
        }
        catch (Exception ex) when (ex is InvalidProtocolBufferException or InvalidJsonException)
        {
            // Written by a newer version, or damaged. The default effect is a safe start.
        }
    }

    /// <summary>
    /// Changes the effect.
    /// </summary>
    /// <param name="effect">The <see cref="Effect"/>.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <returns>The effect with its values brought into range.</returns>
    public async Task<Effect> SetAsync(Effect effect, CancellationToken cancellationToken)
    {
        await _saveLock.WaitAsync(cancellationToken);

        try
        {
            var normalized = EffectRenderer.Normalize(effect);

            _current = normalized;
            Changed?.Invoke();

            await using var scope = _scopeFactory.CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var setting = await context.Settings.FirstOrDefaultAsync(s => s.Module == Module && s.Name == Name, cancellationToken);

            if (setting == null)
            {
                setting = new() { Module = Module, Name = Name };
                context.Settings.Add(setting);
            }

            setting.StringValue = JsonFormatter.Default.Format(normalized);

            await context.SaveChangesAsync(cancellationToken);

            return normalized;
        }
        finally
        {
            _saveLock.Release();
        }
    }
}
