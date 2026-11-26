using System;
using System.Threading;
using UnityEngine;

namespace ArHunt.Core
{
    public enum InputOutcome
    {
        Accepted,
        Rejected,
        Cancelled,
    }

    public readonly struct HuntInputResult
    {
        public readonly HuntInput Input;
        public readonly InputOutcome Outcome;
        public readonly string Message;
        public long RequestId => Input.RequestId;
        public bool Accepted => Outcome == InputOutcome.Accepted;

        public HuntInputResult(HuntInput input, InputOutcome outcome, string message)
        {
            Input = input;
            Outcome = outcome;
            Message = message;
        }
    }

    // Shared by forwarded input copies; a request completes at most once, including queue cancellation.
    internal sealed class InputResponse
    {
        static long nextId;
        public readonly long Id = Interlocked.Increment(ref nextId);
        Action<HuntInputResult> callback;

        public InputResponse(Action<HuntInputResult> callback)
        {
            this.callback = callback;
        }

        public void Complete(HuntInputResult result)
        {
            var handler = Interlocked.Exchange(ref callback, null);
            if (handler == null)
                return;
            try
            {
                handler(result);
            }
            catch (Exception error)
            {
                Debug.LogException(error);
            }
        }
    }
}
