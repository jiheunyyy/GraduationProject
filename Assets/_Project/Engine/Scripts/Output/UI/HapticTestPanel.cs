using System;
using System.Text;
using ArHunt;
using ArHunt.Core;
using UnityEngine;

namespace ArHunt
{
    public sealed class HapticTestPanel
    {
        static readonly string[] Names =
        {
            "물 · 출렁임",
            "나무 · 강한 한 번",
            "풀 · 불규칙 떨림",
            "흙 · 묵직하게",
            "모래 · 빠른 떨림",
            "돌 · 톡톡톡",
        };

        public void Draw(HuntSession app, PhoneTestHud host)
        {
            var output = app.Haptics;
            if (!output)
                return;
            float scale = Mathf.Min(Screen.width / 1000f, Screen.height / 700f),
                width = Screen.width / scale;
            ScaledGui.Begin(1000, 700);
            ScaledGui.Panel(new Rect(16, 12, width - 32, 675));
            ScaledGui.Label(new Rect(30, 23, 450, 40), "7단계 재질·거리 진동 시험", 24, Color.cyan);
            if (GUI.Button(new Rect(width - 416, 23, 120, 38), "깊이 시험"))
            {
                output.Stop("시험 화면 변경");
                host.hapticTab = false;
                host.depthTab = true;
            }
            if (GUI.Button(new Rect(width - 284, 23, 120, 38), "손전등 시험"))
            {
                output.Stop("시험 화면 변경");
                host.hapticTab = host.depthTab = false;
                host.torchTab = true;
            }
            if (GUI.Button(new Rect(width - 152, 23, 120, 38), "입력 시험"))
            {
                output.Stop("시험 화면 변경");
                host.hapticTab = host.depthTab = host.torchTab = false;
            }
            ScaledGui.Label(
                new Rect(30, 82, width - 60, 68),
                $"진동 장치 {(output.Available ? "있음" : "없음 / PC")} · 진폭 조절 {(output.AmplitudeControl ? "지원" : "미지원")}\n{output.DeviceStatus}",
                19
            );
            float leftWidth = Mathf.Min(470, width * .46f),
                x = 30 + leftWidth + 32,
                rightWidth = width - x - 30;
            ScaledGui.Label(new Rect(30, 159, leftWidth, 36), "재질 버튼: 선택한 패턴 한 번 재생", 19);
            for (int i = 0; i < 6; i++)
                if (
                    GUI.Button(
                        new Rect(30 + i % 2 * (leftWidth * .5f + 4), 204 + i / 2 * 62, leftWidth * .5f - 4, 50),
                        Names[i]
                    )
                )
                    app.TestHaptics((FloorMaterial)i);
            if (
                GUI.Button(
                    new Rect(30, 402, leftWidth, 44),
                    output.RepeatTest ? "반복 시험 ON → OFF" : "반복 시험 OFF → ON"
                )
            )
                output.RepeatTest = !output.RepeatTest;
            if (
                GUI.Button(
                    new Rect(30, 458, leftWidth, 44),
                    output.WithSound ? "소리 동시 시험 ON → OFF" : "소리 동시 시험 OFF → ON"
                )
            )
                output.WithSound = !output.WithSound;
            if (GUI.Button(new Rect(30, 514, leftWidth, 48), "즉시 진동·시험 소리 중지"))
                output.Stop("사용자 중지");
            ScaledGui.Label(
                new Rect(30, 579, leftWidth, 84),
                "패턴·세기는 재생 시작 때 정해요.\n슬라이더 변경은 다음 패턴부터 적용돼요.\n소리는 교체 가능한 임시 재질 시험 소리예요.",
                17
            );
            ScaledGui.Label(
                new Rect(x, 163, rightWidth, 34),
                $"시험 수평 거리 {output.TestDistance:F2}m · 다음 세기 {output.NextStrength:P0}",
                19
            );
            output.TestDistance = GUI.HorizontalSlider(
                new Rect(x, 211, rightWidth, 30),
                output.TestDistance,
                0,
                app.settings.hapticFarDistance + 1
            );
            if (GUI.Button(new Rect(x, 254, rightWidth / 3 - 4, 40), "가까이"))
                output.TestDistance = app.settings.hapticNearDistance;
            if (GUI.Button(new Rect(x + rightWidth / 3, 254, rightWidth / 3 - 4, 40), "중간"))
                output.TestDistance = (app.settings.hapticNearDistance + app.settings.hapticFarDistance) * .5f;
            if (GUI.Button(new Rect(x + rightWidth * 2 / 3, 254, rightWidth / 3 - 4, 40), "범위 밖"))
                output.TestDistance = app.settings.hapticFarDistance + .5f;
            ScaledGui.Label(
                new Rect(x, 316, rightWidth, 91),
                $"현재 패턴: {Names[(int)output.Material]}\n시작 시 거리 {output.SnapshotDistance:F2}m · 세기 {output.Pattern?.Strength ?? 0:P0}\n패턴 {output.Cycles}회 · {(output.Playing ? "재생 중" : "대기")} · 실제 API 요청 {output.HardwareRequested}",
                18
            );
            ScaledGui.Label(new Rect(x, 420, rightWidth, 66), output.Message, 18, Color.yellow);
            if (output.Pattern != null)
            {
                var p = output.Pattern;
                var text = new StringBuilder("패턴: 시간ms / 계산 진폭(0~255)\n");
                for (int i = 0; i < p.Count; i++)
                    text.Append($"{p.Duration(i)}/{p.Amplitude(i)}  ");
                ScaledGui.Label(new Rect(x, 496, rightWidth, 104), text.ToString(), 16);
            }
            ScaledGui.Label(
                new Rect(x, 610, rightWidth, 62),
                "진폭 미지원 폰은 리듬만 비교해 주세요.\n진동과 소리의 실제 동시성은 폰에서 확인해요.",
                16
            );
            ScaledGui.End();
        }
    }
}
