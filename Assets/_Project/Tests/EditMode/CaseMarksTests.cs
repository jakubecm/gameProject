using ColdShutdown.Core;
using NUnit.Framework;

namespace ColdShutdown.Tests.EditMode
{
    public class CaseMarksTests
    {
        private static readonly HallNode Node = new HallNode("B", 2);
        private static readonly AisleId North = new AisleId(Node, HallAisle.North);
        private static readonly AisleId South = new AisleId(Node, HallAisle.South);

        [Test]
        public void AClickOnAnAisle_CyclesOnlyThatAisle()
        {
            var marks = new CaseMarks();
            int changes = 0;
            marks.Changed += () => changes++;
            Assert.AreEqual(AisleMark.Unknown, marks.Get(North));

            marks.Cycle(North);
            Assert.AreEqual(AisleMark.Suspect, marks.Get(North));
            Assert.AreEqual(AisleMark.Unknown, marks.Get(South));
            marks.Cycle(North);
            Assert.AreEqual(AisleMark.RuledOut, marks.Get(North));
            marks.Cycle(North);
            Assert.AreEqual(AisleMark.Unknown, marks.Get(North));
            Assert.AreEqual(3, changes);
        }

        [Test]
        public void AClickOnANode_MovesBothAislesTogether()
        {
            var marks = new CaseMarks();
            foreach (var expected in new[] { AisleMark.Suspect, AisleMark.RuledOut, AisleMark.Unknown })
            {
                marks.CycleNode(Node);
                Assert.AreEqual(expected, marks.Get(North));
                Assert.AreEqual(expected, marks.Get(South));
            }
        }

        [Test]
        public void AClickOnANode_WithAislesThatDiffer_MeetsOneStepAfterTheOneBehind()
        {
            var marks = new CaseMarks();
            marks.Cycle(North);
            marks.Cycle(North); // ruled out, the south one unknown
            marks.CycleNode(Node);
            Assert.AreEqual(AisleMark.Suspect, marks.Get(North));
            Assert.AreEqual(AisleMark.Suspect, marks.Get(South));
        }

        [Test]
        public void ANewRun_StartsWithoutMarksAndWithAnEmptyLog()
        {
            var nodes = RunTestHalls.MapHall;
            var first = new RunState(RunCase.Create(nodes, 1));
            first.Marks.Cycle(new AisleId(nodes[0], HallAisle.North));
            first.Log.RecordRow(2);
            Assert.AreEqual(2, first.Log.TraceRow);

            var second = new RunState(RunCase.Create(nodes, 2));
            Assert.AreEqual(AisleMark.Unknown, second.Marks.Get(new AisleId(nodes[0], HallAisle.North)));
            Assert.IsFalse(second.Log.TraceRow.HasValue);
        }
    }
}
