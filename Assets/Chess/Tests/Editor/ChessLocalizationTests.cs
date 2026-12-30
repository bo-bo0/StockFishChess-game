using System;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace StockFishChess.Chess.Tests
{
    public sealed class ChessLocalizationTests
    {
        [TearDown]
        public void ResetLanguage() => ChessLocalization.SetLanguage(GameLanguage.EnglishUS);

        [TestCase("en", "US", GameLanguage.EnglishUS)]
        [TestCase("en", "GB", GameLanguage.EnglishUK)]
        [TestCase("en", "AU", GameLanguage.EnglishUS)]
        [TestCase("EN", "gb", GameLanguage.EnglishUK)]
        [TestCase("en-GB", null, GameLanguage.EnglishUK)]
        [TestCase("en_Latn_GB", null, GameLanguage.EnglishUK)]
        [TestCase("en-GB", "US", GameLanguage.EnglishUS)]
        [TestCase(" it-IT ", null, GameLanguage.Italian)]
        [TestCase("es", "MX", GameLanguage.Spanish)]
        [TestCase("de", "AT", GameLanguage.German)]
        [TestCase("ru-RU", null, GameLanguage.Russian)]
        [TestCase("fr", "CA", GameLanguage.French)]
        [TestCase("pt", "BR", GameLanguage.EnglishUS)]
        [TestCase("ja", "JP", GameLanguage.EnglishUS)]
        [TestCase("", "GB", GameLanguage.EnglishUS)]
        [TestCase(null, null, GameLanguage.EnglishUS)]
        public void DeviceLocaleSelectsSupportedLanguageOrUsEnglish(string language, string country, GameLanguage expected)
        {
            Assert.That(ChessLocalization.Detect(language, country), Is.EqualTo(expected));
        }

        [Test]
        public void EnglishVariantsAndUnknownTextHaveSafeFallbacks()
        {
            ChessLocalization.SetLanguage(GameLanguage.EnglishUK);
            Assert.That(ChessLocalization.Locale, Is.EqualTo("en-GB"));
            Assert.That(ChessLocalization.Text("Color"), Is.EqualTo("Colour"));
            Assert.That(ChessLocalization.Text("Your turn"), Is.EqualTo("Your turn"));
            ChessLocalization.SetLanguage((GameLanguage)100);
            Assert.That(ChessLocalization.Locale, Is.EqualTo("en-US"));
            Assert.That(ChessLocalization.Text("Color"), Is.EqualTo("Color"));
            Assert.That(ChessLocalization.Text("Custom preset name"), Is.EqualTo("Custom preset name"));
            Assert.That(ChessLocalization.Text(null), Is.Null);
        }

        [Test]
        public void EveryTranslationPreservesFormatArguments([Values] GameLanguage language)
        {
            ChessLocalization.SetLanguage(language);
            foreach (string key in ChessLocalization.Keys)
            {
                string text = ChessLocalization.Text(key);
                Assert.That(text, Is.Not.Null.And.Not.Empty, language + ": " + key);
                CollectionAssert.AreEquivalent(
                    Regex.Matches(key, @"\{\d+\}").Cast<Match>().Select(match => match.Value),
                    Regex.Matches(text, @"\{\d+\}").Cast<Match>().Select(match => match.Value), language + ": " + key);
                Assert.DoesNotThrow(() => ChessLocalization.Format(key, "A", "B"), language + ": " + key);
            }
        }

        [Test]
        public void SavedSceneAndConfiguredPresetsAreCoveredByTheCatalog()
        {
            const string path = "Assets/Scenes/ChessGame.unity";
            Scene scene = SceneManager.GetSceneByPath(path);
            bool alreadyLoaded = scene.isLoaded;
            if (!alreadyLoaded) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var keys = ChessLocalization.Keys.ToHashSet();
                foreach (Text label in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Text>(true)))
                    if (!string.IsNullOrWhiteSpace(label.text) && label.text.Any(char.IsLetter))
                        Assert.That(keys.Contains(label.text), Is.True, label.name + ": " + label.text);
                var config = Resources.Load<ChessConfiguration>("ChessConfiguration");
                foreach (DifficultyPreset preset in config.Difficulties.Concat(DifficultyPreset.Defaults()))
                {
                    Assert.That(keys.Contains(preset.Name), Is.True, preset.Name);
                    Assert.That(keys.Contains(preset.Description), Is.True, preset.Description);
                }
                foreach (TimePreset preset in config.TimeControls.Concat(TimePreset.Defaults()))
                    Assert.That(keys.Contains(preset.Name), Is.True, preset.Name);
            }
            finally { if (!alreadyLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        [Test]
        public void BuiltInFontSupportsEveryTranslation([Values] GameLanguage language)
        {
            ChessLocalization.SetLanguage(language);
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            string characters = new string(string.Concat(ChessLocalization.Keys.Select(ChessLocalization.Text)).Distinct().Where(c => !char.IsWhiteSpace(c)).ToArray());
            font.RequestCharactersInTexture(characters, 20);
            foreach (char character in characters)
                Assert.That(font.HasCharacter(character), Is.True, language + ": missing " + character);
        }

        [Test]
        public void EveryResultUsesTheSelectedLanguage([Values] GameLanguage language)
        {
            foreach (EndReason reason in Enum.GetValues(typeof(EndReason)))
                foreach (Side winner in new[] { Side.White, Side.Black })
                {
                    var result = new GameResult(reason, winner);
                    ChessLocalization.SetLanguage(GameLanguage.EnglishUS);
                    string source = ChessApplication.ResultText(result, Side.White);
                    ChessLocalization.SetLanguage(language);
                    Assert.That(ChessApplication.ResultText(result, Side.White), Is.EqualTo(ChessLocalization.Text(source)));
                }
        }
    }
}
