using System.Diagnostics;
using Debug = UnityEngine.Debug;

namespace ArHunt
{
    /// <summary>Counts all preparation work in one frame together and gives only the first step a search budget.</summary>
    internal sealed class FieldPreparationTiming
    {
        public const double SlowFrameMs = 8;
        readonly Stopwatch clock = new Stopwatch();
        int lastFrame = -1;
        bool countedSlow;
        double viewMs;
        float nextLogTime;

        public double FrameMs { get; private set; }
        public double MaxFrameMs { get; private set; }
        public int Frames { get; private set; }
        public int SlowFrames { get; private set; }

        public void RecordViewTime(double elapsedMs) => viewMs = elapsedMs;

        public double BeginStep(int frame, double searchBudgetMs)
        {
            clock.Restart();
            return lastFrame == frame ? 0 : searchBudgetMs;
        }

        public void EndStep(int frame, float now, FieldPreparer preparer)
        {
            clock.Stop();
            if (lastFrame != frame)
            {
                lastFrame = frame;
                Frames++;
                FrameMs = 0;
                countedSlow = false;
            }
            FrameMs += clock.Elapsed.TotalMilliseconds + viewMs;
            viewMs = 0;
            MaxFrameMs = System.Math.Max(MaxFrameMs, FrameMs);
            if (countedSlow || FrameMs <= SlowFrameMs)
                return;
            countedSlow = true;
            SlowFrames++;
            if (now < nextLogTime)
                return;
            nextLogTime = now + 2;
            Debug.Log(
                $"[Field] slow preparation frame {FrameMs:F1} ms · over {SlowFrameMs:F0} ms {SlowFrames}/{Frames} frames · max {MaxFrameMs:F1} ms (search {preparer.SearchingCount}, revalidations {preparer.Revalidations})"
            );
        }
    }
}
