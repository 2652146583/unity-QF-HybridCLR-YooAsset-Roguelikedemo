using System;
using System.Linq;
using HotUpdate.Audio;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CardboardBattle.Tests
{
    public class AudioAssetTests
    {
        [Test] public void BankContainsEveryCueAndAllRuntimeClipsAreSmallMonoAssets()
        {
            var bank=AssetDatabase.LoadAssetAtPath<CardboardAudioBank>("Assets/HotUpdate/Configs/Audio/CardboardAudioBank.asset");
            Assert.That(bank,Is.Not.Null);Assert.That(bank.Cues.Length,Is.EqualTo(Enum.GetValues(typeof(AudioCue)).Length));
            Assert.That(bank.Cues.Select(c=>c.Cue).Distinct().Count(),Is.EqualTo(bank.Cues.Length));
            foreach(var c in bank.Cues){Assert.That(c.Clips.Length,Is.GreaterThan(0));Assert.That(c.Clips.All(x=>x!=null),Is.True);}
            var all=bank.Cues.SelectMany(c=>c.Clips).Concat(new[]{bank.MenuMusic,bank.BattleMusic,bank.DangerMusic}).ToArray();
            Assert.That(all.Distinct().Count(),Is.EqualTo(26));
            foreach(var clip in all)
            {
                Assert.That(clip.channels,Is.EqualTo(1));Assert.That(clip.frequency,Is.EqualTo(22050));Assert.That(clip.length,Is.GreaterThan(0));
                Assert.That(AssetDatabase.GetAssetPath(clip),Does.StartWith("Assets/Art/Audio/"));
                var settings=((AudioImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(clip))).defaultSampleSettings;
                bool music=clip.name.Contains("Music");
                Assert.That(settings.loadType,Is.EqualTo(music?AudioClipLoadType.CompressedInMemory:AudioClipLoadType.DecompressOnLoad));
                Assert.That(settings.compressionFormat,Is.EqualTo(music?AudioCompressionFormat.Vorbis:AudioCompressionFormat.ADPCM));
            }
            var deps=AssetDatabase.GetDependencies(AssetDatabase.GetAssetPath(bank),true);
            Assert.That(deps.Any(p=>p.Contains("PaperTheatre")||p.Contains("Audio/Editor")),Is.False);
            Assert.That(bank.MenuMusic.length,Is.EqualTo(16).Within(.001));Assert.That(bank.BattleMusic.length,Is.EqualTo(32).Within(.001));
        }
    }
}
