using UnityEngine;

namespace ArHunt
{
    // What the camera's depth is read for: real objects on the floor, and the hand held in front of the field.
    public sealed partial class GameSettings
    {
        [Header("장애물 / 빛")]
        public float obstacleRadius = 0.3f;
        public float obstacleMinimumHeight = 0.1f;

        [Header("현실 물건 인식 · 물건은 상자 버튼으로 직접 등록 (자동 등록은 2026-10-31 삭제)")]
        [Tooltip(
            "상자 버튼으로 등록할 때 + 주변 이 반경(m) 안의 솟은 깊이 점으로 물건 외곽선을 그립니다. 못 찾으면 원으로 표시합니다."
        )]
        [Min(.05f)]
        public float obstacleOutlineSearchRadius = .4f;

        [Tooltip("외곽선에 쓰는 깊이 점의 최소 바닥 위 높이(m). 작은 물건도 잡히도록 자동 인식 기준보다 낮습니다.")]
        [Min(.01f)]
        public float obstacleOutlineMinimumHeight = .06f;

        [Tooltip("외곽선을 만들 때 모아 두는 최근 깊이 프레임 시간(초).")]
        [Min(.1f)]
        public float obstacleOutlineSeconds = .5f;

        [Tooltip("실제 손·물건이 굴과 두더지 앞에 오면 가려지게 합니다(AR 깊이 가림).")]
        public bool arOcclusion = true;

        [Min(.1f)]
        public float idleDepthInterval = .5f;

        [Tooltip("가림을 켤 때 굴 모델을 실제 바닥보다 이만큼 띄워 바닥 깊이 잡음에 깜빡이지 않게 합니다(m).")]
        [Range(0, .05f)]
        public float holeOcclusionLift = .015f;
        public UnityEngine.XR.ARSubsystems.EnvironmentDepthMode arOcclusionDepthMode = UnityEngine
            .XR
            .ARSubsystems
            .EnvironmentDepthMode
            .Medium;

        [Range(0, 255)]
        public int obstacleDepthConfidence = 128;

        [Min(.01f)]
        public float obstacleSampleInterval = .15f;

        [Min(.01f)]
        public float obstacleMinimumDepth = .25f,
            obstacleScanRange = 3;

        [Min(.01f)]
        public float obstacleMaximumHeight = 1.2f;

        [Min(.01f)]
        public float obstacleConfidenceTimeTolerance = .03f,
            obstacleCameraTimeTolerance = .1f;

        [Tooltip("높이 지도에서 제외할 플레이어 바닥 위치 주변 반경(m). 폰을 든 사람의 다리를 물건으로 오인하지 않게")]
        [Min(0)]
        public float obstaclePlayerExclusionRadius = .5f;

        [Min(1)]
        public int obstacleScanColumns = 80,
            obstacleScanRows = 60;

        [Min(.01f)]
        public float obstacleClusterCell = .1f,
            obstacleMaximumWidth = .8f;

        [Min(1)]
        public int obstacleMinimumSamples = 5,
            obstacleStableFrames = 3,
            obstacleMaximumCandidates = 24;

        [Min(.01f)]
        public float obstacleMatchDistance = .25f,
            obstacleHitGap = .4f,
            obstacleExpirySeconds = .75f;

        [Tooltip(
            "스캔 때의 높이보다 obstacleMinimumHeight 이상 높아진 상태가 이 시간 이상 유지되어야 새 물건으로 봅니다."
        )]
        [Min(.1f)]
        public float obstacleChangePersistSeconds = 1;

        [Tooltip("최근 관측 중 이 비율 이상이 높아져 있어야 합니다. 순간 잡음 제거")]
        [Range(.5f, 1)]
        public float obstacleChangeFraction = .75f;

        [Tooltip("붙어 있는 변화 칸(10cm)이 이 개수 이상이어야 물건으로 봅니다.")]
        [Min(1)]
        public int obstacleChangeMinimumCells = 3;

        internal const int MinimumObstacleReferenceFrames = 5;

        [Tooltip("스캔 때 이 프레임 수 이상 본 칸만 비교합니다. 그 밖의 칸은 기존 환경으로 학습")]
        [Min(MinimumObstacleReferenceFrames)]
        public int obstacleReferenceFrames = MinimumObstacleReferenceFrames;

        [Header("손 전경 가림 · 바닥 색상 판정과 독립")]
        [Tooltip("손 전경 가림 표시만 제어합니다. 꺼도 가위바위보 입력 인식은 계속합니다.")]
        public bool handForeground = true;

        [Range(128, 640)]
        public int handImageLongEdge = 320;

        [Range(.033f, .2f)]
        public float handFrameInterval = .05f;

        [Tooltip("손이 보이지 않는 동안의 인식 간격(초). 손이 다시 보이면 위 간격으로 돌아갑니다. 발열을 줄입니다.")]
        [Range(.05f, .5f)]
        public float handIdleFrameInterval = .15f;

        [Tooltip("손목 뒤로 팔뚝까지 가립니다(손과 이어진 같은 색만).")]
        public bool handForearm = true;

        [Tooltip("인식이 늦은 만큼 손이 움직인 쪽으로 가림을 밀어 그립니다. 0이면 끕니다.")]
        [Range(0, 1.5f)]
        public float handMotionPrediction = 1f;

        [Tooltip(
            "손 가장자리를 화면 해상도의 카메라 색으로 다시 판정합니다(GPU). 끄면 낮은 해상도 마스크를 그대로 씁니다."
        )]
        public bool handEdgeRefine = true;

        [Tooltip(
            "가장자리 판정에서 손 색 범위를 이만큼 넓힙니다. 화면에 그려진 카메라 색과 인식에 쓴 색의 작은 차이를 흡수합니다."
        )]
        [Range(0, 10)]
        public float handEdgeSlack = 3f;

        [Range(.08f, .4f)]
        public float handMaskMaximumAge = .2f;
    }
}
