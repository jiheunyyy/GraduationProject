using System;

namespace ArHunt.Core
{
    public interface ITorchDevice
    {
        bool Available { get; }
        bool Supported { get; }
        bool IsOn { get; }
        void Request(bool on);
    }

    public enum TorchState
    {
        Idle,
        AwaitingOn,
        Holding,
        AwaitingOff,
        Blocked,
    }

    /// <summary>Absolute, unscaled time; loss of a device never proves that the LED is off.</summary>
    public sealed class TorchPulse
    {
        readonly ITorchDevice device;
        readonly double timeout;
        double deadline,
            hold,
            nextRetry;
        bool offSent;
        public TorchState State { get; private set; }
        public string Message { get; private set; } = "대기";
        public string LastOffReason { get; private set; } = "초기화";
        public double OnLatency { get; private set; }
        public double OffLatency { get; private set; }
        double requestedAt;

        public TorchPulse(ITorchDevice device, double timeout)
        {
            if (device == null || timeout <= 0 || double.IsNaN(timeout) || double.IsInfinity(timeout))
                throw new ArgumentException();
            this.device = device;
            this.timeout = timeout;
        }

        public bool Start(double now, double seconds)
        {
            if (seconds <= 0 || double.IsNaN(seconds) || double.IsInfinity(seconds))
                throw new ArgumentException("Invalid pulse duration");
            if (State != TorchState.Idle)
            {
                Message = "소등 확인 전 · 추가 점등 보류";
                return false;
            }
            try
            {
                if (!device.Available || !device.Supported)
                {
                    Message = "현재 카메라 점등 불가 · 화면 효과";
                    return false;
                }
                if (device.IsOn)
                {
                    Stop(now, "기존 점등 소등");
                    return false;
                }
                device.Request(true);
                hold = seconds;
                requestedAt = now;
                deadline = now + timeout;
                State = TorchState.AwaitingOn;
                Message = "켜기 요청 · 실제 상태 확인 중";
                return true;
            }
            catch (Exception e)
            {
                Stop(now, "점등 오류: " + e.Message);
                return false;
            }
        }

        public void Stop(double now, string reason)
        {
            State = TorchState.AwaitingOff;
            LastOffReason = reason;
            Message = reason + " · 끄기 확인 중";
            requestedAt = now;
            deadline = now + timeout;
            nextRetry = now;
            offSent = false;
            SendOff();
        }

        void SendOff()
        {
            try
            {
                if (!offSent && device.Available)
                {
                    device.Request(false);
                    offSent = true;
                }
            }
            // A failing request is retried only after the timeout, never every frame.
            catch (Exception e)
            {
                State = TorchState.Blocked;
                nextRetry = deadline;
                Message = "소등 요청 오류: " + e.Message;
            }
        }

        public void Tick(double now)
        {
            try
            {
                if (State == TorchState.Idle)
                    return;
                if (!device.Available)
                {
                    if (State == TorchState.AwaitingOn || State == TorchState.Holding)
                        Stop(now, "카메라 연결 상실");
                    offSent = false;
                    Message = "카메라 연결 대기 · 소등 여부 미확인";
                    return;
                }
                if (State == TorchState.AwaitingOn)
                {
                    if (device.IsOn)
                    {
                        OnLatency = now - requestedAt;
                        deadline = now + hold;
                        State = TorchState.Holding;
                        Message = "API 켜짐 확인 · 자동 소등 예정";
                    }
                    else if (now >= deadline)
                        Stop(now, "켜짐 확인 시간 초과 · 화면 효과");
                }
                else if (State == TorchState.Holding && now >= deadline)
                    Stop(now, "점등 시간 종료");
                else if (State == TorchState.AwaitingOff || State == TorchState.Blocked)
                {
                    if (!offSent && now >= nextRetry)
                    {
                        requestedAt = now;
                        deadline = now + timeout;
                        SendOff();
                    }
                    if (!device.IsOn && offSent)
                    {
                        OffLatency = now - requestedAt;
                        State = TorchState.Idle;
                        Message = "API 꺼짐 확인";
                    }
                    else if (offSent && now >= deadline)
                    {
                        // Blocked still refuses new pulses, but keeps re-sending Off once per timeout until confirmed.
                        State = TorchState.Blocked;
                        offSent = false;
                        nextRetry = now;
                        Message = "소등 미확인 · 끄기 재요청 중";
                    }
                }
            }
            catch (Exception e)
            {
                if (State == TorchState.AwaitingOn || State == TorchState.Holding)
                    Stop(now, "상태 조회 오류: " + e.Message);
                else
                {
                    State = TorchState.Blocked;
                    Message = "소등 상태 오류: " + e.Message;
                }
            }
        }
    }
}
