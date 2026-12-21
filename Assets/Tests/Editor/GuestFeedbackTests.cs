using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ResortEmpire.NPC;
using ResortEmpire.UI;
using ResortEmpire.World;

namespace ResortEmpire.Tests
{
    public class GuestFeedbackTests
    {
        private const float Wait = GuestFeedback.MinShowSeconds;
        private static readonly NeedType[] Needs = (NeedType[])Enum.GetValues(typeof(NeedType));
        private static readonly QueueState[] Talked = { QueueState.Bottleneck, QueueState.Recovering, QueueState.Satisfied };

        private static QueueState AllOk(NeedType need) => QueueState.Ok;

        private static GuestFeedback Greeted(float now = 10f)
        {
            var feedback = new GuestFeedback(new Random(1));
            feedback.Greet(now);
            return feedback;
        }

        [Test]
        public void ShownPanel_StartsWithACalmLine()
        {
            var feedback = Greeted();
            feedback.Report(NeedType.Food, QueueState.Bottleneck);
            feedback.Tick(10f + Wait, AllOk);
            feedback.Greet(20f);
            CollectionAssert.Contains(GuestFeedback.CalmLines, feedback.Text);

            feedback.Tick(20f + Wait, AllOk);
            CollectionAssert.Contains(GuestFeedback.CalmLines, feedback.Text, "The news from before the wave is forgotten.");
        }

        [Test]
        public void EveryNeed_HasThreeLinesForEveryStateWorthMentioning()
        {
            foreach (var need in Needs)
            foreach (var state in Talked)
            {
                Assert.AreEqual(3, GuestFeedback.LinesFor(need, state)?.Length, $"{need} {state}");
            }

            Assert.IsNull(GuestFeedback.LinesFor(NeedType.Food, QueueState.Ok));
        }

        [Test]
        public void NoLine_IsUsedTwice()
        {
            var all = GuestFeedback.AllLines().ToList();
            CollectionAssert.AllItemsAreUnique(all);
            Assert.AreEqual(6 + Needs.Length * Talked.Length * 3, all.Count);
        }

        [Test]
        public void QueueChange_IsSaidAboutItsNeedAndState()
        {
            var feedback = Greeted();
            feedback.Report(NeedType.Drinks, QueueState.Satisfied);
            feedback.Tick(10f + Wait, AllOk);
            CollectionAssert.Contains(GuestFeedback.LinesFor(NeedType.Drinks, QueueState.Satisfied), feedback.Text);
        }

        [Test]
        public void Line_StaysThreeSeconds()
        {
            var feedback = Greeted();
            string greeting = feedback.Text;
            feedback.Report(NeedType.Food, QueueState.Bottleneck);
            feedback.Tick(10f + Wait - 0.1f, AllOk);
            Assert.AreEqual(greeting, feedback.Text);

            feedback.Tick(10f + Wait, AllOk);
            CollectionAssert.Contains(GuestFeedback.LinesFor(NeedType.Food, QueueState.Bottleneck), feedback.Text);
        }

        [Test]
        public void SeveralChanges_TheWorstIsSaid()
        {
            var feedback = Greeted();
            feedback.Report(NeedType.Food, QueueState.Bottleneck);
            feedback.Report(NeedType.Drinks, QueueState.Satisfied);
            feedback.Report(NeedType.Rooms, QueueState.Recovering);
            feedback.Tick(10f + Wait, AllOk);
            CollectionAssert.Contains(GuestFeedback.LinesFor(NeedType.Food, QueueState.Bottleneck), feedback.Text);
        }

        [Test]
        public void EquallyBadChanges_TheLaterIsSaid()
        {
            var feedback = Greeted();
            feedback.Report(NeedType.Food, QueueState.Satisfied);
            feedback.Report(NeedType.Drinks, QueueState.Satisfied);
            feedback.Tick(10f + Wait, AllOk);
            CollectionAssert.Contains(GuestFeedback.LinesFor(NeedType.Drinks, QueueState.Satisfied), feedback.Text);
        }

        [Test]
        public void NeedThatChangedAgain_CountsWithItsLatestState()
        {
            var feedback = Greeted();
            feedback.Report(NeedType.Food, QueueState.Bottleneck);
            feedback.Report(NeedType.Drinks, QueueState.Recovering);
            feedback.Report(NeedType.Food, QueueState.Satisfied);
            feedback.Tick(10f + Wait, AllOk);
            CollectionAssert.Contains(GuestFeedback.LinesFor(NeedType.Drinks, QueueState.Recovering), feedback.Text, "Food is fine by now.");
        }

        [Test]
        public void Silence_GuestTalksAboutTheWorstQueueStillInTrouble()
        {
            var feedback = Greeted();
            var states = new Dictionary<NeedType, QueueState> { [NeedType.Rooms] = QueueState.Recovering, [NeedType.Relax] = QueueState.Bottleneck };
            feedback.Tick(10f + Wait, need => states.TryGetValue(need, out var state) ? state : QueueState.Satisfied);
            CollectionAssert.Contains(GuestFeedback.LinesFor(NeedType.Relax, QueueState.Bottleneck), feedback.Text);
        }

        [Test]
        public void Silence_AllCalm_GuestSaysACalmLine()
        {
            var feedback = Greeted();
            string greeting = feedback.Text;
            feedback.Tick(10f + Wait, need => QueueState.Satisfied);
            CollectionAssert.Contains(GuestFeedback.CalmLines, feedback.Text);
            Assert.AreNotEqual(greeting, feedback.Text, "A new line, not the same one again.");
        }

        [Test]
        public void SameState_NeverRepeatsTheLineTwiceInARow()
        {
            var feedback = Greeted();
            float now = 10f;
            string previous = feedback.Text;
            for (int i = 0; i < 50; i++)
            {
                now += Wait;
                feedback.Report(NeedType.Relax, QueueState.Bottleneck);
                feedback.Tick(now, AllOk);
                Assert.AreNotEqual(previous, feedback.Text, $"Line {i}");
                previous = feedback.Text;
            }
        }

        // A text 30 units long; every line holds as many units as the width.
        private static float HeightOf30UnitsAt(float width) => (float)Math.Ceiling(30f / width) * 20f;

        [Test]
        public void TwoLines_AreMadeAboutEquallyLong()
        {
            float width = WaveNeedsPanel.BalancedWidth(HeightOf30UnitsAt, 25f);
            Assert.AreEqual(15f, width, 0.1f, "25 + 5 becomes 15 + 15.");
            Assert.AreEqual(HeightOf30UnitsAt(25f), HeightOf30UnitsAt(width), "Still two lines.");
        }

        [Test]
        public void OneLine_StaysOneLine()
        {
            float width = WaveNeedsPanel.BalancedWidth(HeightOf30UnitsAt, 40f);
            Assert.AreEqual(HeightOf30UnitsAt(40f), HeightOf30UnitsAt(width));
        }

        // Every letter and space is one unit wide.
        private static float Letters(string line) => line.Length;

        [Test]
        public void TwoLines_TopIsAboutOneAndAHalfTimesTheBottom()
        {
            // Breaks of "aaaa bbbb cccc dddd eeee": 4/19, 9/14, 14/9, 19/4; 14/9 is nearest to 1.5.
            var lines = WaveNeedsPanel.SplitInTwo("aaaa bbbb cccc dddd eeee", Letters, 20f);
            Assert.AreEqual(("aaaa bbbb cccc", "dddd eeee"), lines);
        }

        [Test]
        public void TwoLines_AClearlyLongerTopBeatsOneNearerTheRatio()
        {
            // Breaks within 12: 5/10, 8/7 (nearer 1.5, but hardly longer) and 11/4 (clearly longer).
            var lines = WaveNeedsPanel.SplitInTwo("aa bb cc dd eeee", Letters, 12f);
            Assert.AreEqual(("aa bb cc dd", "eeee"), lines);
        }

        [Test]
        public void TwoLines_BothMustFitTheWidth()
        {
            // 14/9 would be nearer to 1.5, but a 14 wide top line does not fit 12.
            var lines = WaveNeedsPanel.SplitInTwo("aaaa bbbb cccc dddd eeee", Letters, 12f);
            Assert.IsNull(lines, "No break makes both lines fit.");

            lines = WaveNeedsPanel.SplitInTwo("aaaa bbbb cccc dddd", Letters, 12f);
            Assert.AreEqual(("aaaa bbbb", "cccc dddd"), lines);
        }

        [Test]
        public void ShorterLine_IsCentredUnderTheLonger()
        {
            Assert.AreEqual(10f, WaveNeedsPanel.LineIndent(20f), 0.01f);
        }

        [Test]
        public void VeryShortLine_MovesInNoFurtherThanTheLimit()
        {
            Assert.AreEqual(WaveNeedsPanel.MaxLineIndent, WaveNeedsPanel.LineIndent(100f), 0.01f);
        }

        [Test]
        public void ShortQuote_IsCentredAsIfACountStoodOnItsRight()
        {
            // Line 200 wide, 60 kept for the count: the block 100 wide sits in the middle of 140.
            Assert.AreEqual(20f, WaveNeedsPanel.CentredLeft(100f, 200f, 60f), 0.01f);
        }

        [Test]
        public void WideQuote_MovesLeftOnlyAsFarAsItCan()
        {
            Assert.AreEqual(0f, WaveNeedsPanel.CentredLeft(180f, 200f, 60f), 0.01f);
        }

        [Test]
        public void PanelQuotesTheGuest()
        {
            Assert.AreEqual("“Dinner was great!”", WaveNeedsPanel.Quoted("Dinner was great!"));
        }
    }
}
