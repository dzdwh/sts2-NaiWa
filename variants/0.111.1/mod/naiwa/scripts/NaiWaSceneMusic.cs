using System;
using System.Collections.Generic;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Audio;
using MegaCrit.Sts2.Core.Saves;

namespace NaiWa.scripts;

internal static class NaiWaSceneMusic
{
    private static readonly HashSet<AudioStreamPlayer> Players = new();

    internal static AudioStreamPlayer? Play(Node? parent, string path, bool loop = false, Action? onEnded = null)
    {
        if (parent == null || !parent.IsInsideTree()) return null;
        var stream = ResourceLoader.Load<AudioStream>(path);
        if (stream == null) return null;

        var player = new AudioStreamPlayer { Stream = stream };
        player.Finished += () =>
        {
            if (loop && Players.Contains(player))
                player.Play();
            else
                Stop(player);
        };
        player.TreeExiting += () =>
        {
            Release(player);
            onEnded?.Invoke();
        };
        parent.AddChild(player);
        Players.Add(player);
        float volume = SaveManager.Instance.SettingsSave.VolumeBgm;
        SetPlayerVolume(player, volume);
        NAudioManager.Instance?.SetBgmVol(volume);
        player.Play();
        return player;
    }

    internal static void Stop(AudioStreamPlayer? player)
    {
        if (player == null || !GodotObject.IsInstanceValid(player)) return;
        player.Stop();
        Release(player);
        player.QueueFree();
    }

    private static void Release(AudioStreamPlayer player)
    {
        if (Players.Remove(player) && Players.Count == 0)
            NAudioManager.Instance?.SetBgmVol(SaveManager.Instance.SettingsSave.VolumeBgm);
    }

    private static void SetPlayerVolume(AudioStreamPlayer player, float volume)
        => player.VolumeDb = Mathf.LinearToDb(Mathf.Max(volume * volume, 0.0001f));

#if !TOOLS
    [HarmonyPatch(typeof(NAudioManager), nameof(NAudioManager.SetBgmVol))]
    private static class OriginalMusicVolume
    {
        private static void Prefix(ref float volume)
        {
            if (Players.Count == 0) return;
            foreach (var player in Players)
                SetPlayerVolume(player, volume);
            volume = 0f;
        }
    }
#endif
}
