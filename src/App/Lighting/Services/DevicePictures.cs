// Licensed to the Douglife (Doug Montgomery) under one or more agreements.
// The Douglife (Doug Montgomery) licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using ChromaConnect.Common.Extensions;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace ChromaConnect.App.Lighting.Services;

/// <summary>
/// Keeps the pictures that the user picked for their devices. They never leave this PC.
/// </summary>
public class DevicePictures
{
    private readonly string _folder;

    /// <summary>
    /// Creates a <see cref="DevicePictures"/> instance.
    /// </summary>
    /// <param name="configuration">The <see cref="IConfiguration"/>.</param>
    public DevicePictures(IConfiguration configuration)
    {
        _folder = Path.Combine(configuration.GetChromaConnectPath("data"), "pictures");
    }

    /// <summary>
    /// Gets the picture of a device.
    /// </summary>
    /// <param name="device">The name of the device.</param>
    /// <returns>The picture as a data URL, or <see langword="null"/> if there is none.</returns>
    public async Task<string?> GetAsync(string device)
    {
        var path = GetPath(device);

        try
        {
            return File.Exists(path) ? $"data:image/png;base64,{Convert.ToBase64String(await File.ReadAllBytesAsync(path))}" : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The drawing of the device is shown instead.
            return null;
        }
    }

    /// <summary>
    /// Saves the picture of a device.
    /// </summary>
    /// <param name="device">The name of the device.</param>
    /// <param name="png">The picture, as a PNG file.</param>
    /// <returns>A <see cref="Task"/>.</returns>
    public async Task SaveAsync(string device, Stream png)
    {
        Directory.CreateDirectory(_folder);

        await using var file = File.Create(GetPath(device));
        await png.CopyToAsync(file);
    }

    /// <summary>
    /// Removes the picture of a device.
    /// </summary>
    /// <param name="device">The name of the device.</param>
    public void Remove(string device)
    {
        File.Delete(GetPath(device));
    }

    private string GetPath(string device)
    {
        // Device names can hold characters that are not allowed in file names.
        return Path.Combine(_folder, $"{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(device)))[..32]}.png");
    }
}
