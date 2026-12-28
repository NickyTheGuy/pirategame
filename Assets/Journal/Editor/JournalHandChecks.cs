using System;
using UnityEditor;
using UnityEngine;

namespace PirateGame.Journal
{
    public static class JournalHandChecks
    {
        [MenuItem("Pirate Game/Check journal hand")]
        public static void Run()
        {
            const int width = 720, height = 288;
            const string entry = "Curaçao, 18° 24′ N — £16 & 3s.\r\nAt first light…";
            var pen = JournalHand.Pen.Logbook;
            var pixels = new Color32[width * height];
            int Render(string text, int page = 0)
            {
                var hand = new JournalHand(text, width, height, pen);
                Require(hand.MissingCharacters == 0, "Unexpected character substitution");
                hand.Draw(pixels, page);
                int hash = 0;
                for (int i = 0; i < pixels.Length; i++)
                    hash = unchecked(hash * 31 + pixels[i].a);
                return hash;
            }

            int first = Render(entry);
            Require(first != 0 && first == Render(entry.Replace("\r\n", "\n")), "Unstable line breaks");
            Require(first != Render(entry + "!"), "Text edit did not update ink");
            pen.Seed++;
            Require(first != Render(entry), "Seed did not change ink");
            pen.Seed--;
            Require(first == Render(entry), "Seed did not restore ink");
            Require(Render("") == 0, "Empty manuscript left old ink");
            for (int c = 33; c <= 126; c++)
                Require(Render(((char)c).ToString()) != 0, "Missing ASCII character " + c);

            const string heading = "Keys";
            int cursive = Render(heading);
            pen.Style = JournalHand.Script.Caption;
            int caption = Render(heading);
            Require(cursive != caption && caption == Render(heading), "Unstable or missing menu hand");
            pen.Tension = .14f;
            int tighter = Render(heading);
            Require(tighter != caption && tighter == Render(heading), "Unstable or missing stroke tension");
            Require(Render("I") != Render("J") && Render("F11") != Render("F1"), "Ambiguous shortcuts");
            pen.Tension = 0;
            Require(caption == Render(heading), "Tighter strokes changed the original menu hand");
            pen.Style = JournalHand.Script.CompactCaption;
            int compact = Render(heading);
            Require(compact != caption && compact == Render(heading), "Unstable or missing short pen paths");
            Require(Render("Hold Shift") != Render("Hold Left Ctrl"), "Missing shortcut lettering");
            pen.Style = JournalHand.Script.Journal;
            Require(first == Render(entry), "Menu lettering changed the logbook");

            string longWord = new string('W', 130);
            var book = new JournalHand(longWord, width, height, pen);
            Require(book.PageCount > 1, "Long words did not wrap");
            int last = Render(longWord, book.PageCount - 1);
            Require(last != 0 && last != Render(longWord), "Missing or repeated last page");
            Require(last == Render(longWord, book.PageCount - 1), "Random page access changed the pen");
            Require(new JournalHand("one\n\ntwo", width, height, pen).LineCount == 3, "Lost a blank line");
            Require(new JournalHand("⚓🚢", width, height, pen).MissingCharacters == 2, "Incorrect fallback count");
            pen.Weight = 1.75f;
            pen.SlantDegrees = 57;
            pen.Variation = 1.5f;
            for (pen.Seed = 0; pen.Seed < 12; pen.Seed++)
            {
                Render(new string('T', 100));
                for (int row = 1; row <= height; row++)
                    Require(pixels[row * width - 1].a == 0, "Clipped a capital at the right edge");
            }
            Debug.Log("Journal hand checks passed");
        }

        static void Require(bool result, string message)
        {
            if (!result) throw new InvalidOperationException(message);
        }
    }
}
