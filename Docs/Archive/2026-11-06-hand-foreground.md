# 손 전경 가림

## 구현 범위

Android AR 카메라의 CPU 영상을 손 전용 RGB 버퍼로 복사하고, 화면 회전과 카메라 crop을 적용한 세로 영상을 기존 MediaPipe Gesture Recognizer에 전달한다. 한 번에 하나의 백그라운드 작업만 실행하며 큐에 프레임을 쌓지 않는다. 손 추적과 색상 분할은 같은 프레임을 사용한다. 게임판 스캔을 포함해 AR 추적 중에는 실행하고 오프닝/일시정지/추적 중단 시 마스크를 지운다.

`HandForegroundMask`는 관절 주변에서 CIELab 색상 표본을 취하고 손바닥/손가락 주변으로 범위를 제한한 뒤 관절에 연결된 색상 영역만 남긴다. 바닥 색상 분류, 밝기 보정, 재질 누적 데이터와 입력 버퍼를 공유하지 않는다. 원본 카메라 픽셀, FloorGrid, FloorColorAnalysis는 수정하지 않는다. 물리적으로 손이 스캔 영상을 가리는 경우 기존 바닥 높이·신뢰도 필터가 적용되는 구조는 그대로이며, 손 마스크를 바닥 분류에 전달하지 않는다.

`HandForegroundView`는 AR 배경 뒤/가상 모델 앞 순서로 손 영역에 near-plane depth만 기록한다. 색상은 쓰지 않으므로 현재 AR 카메라 영상이 그대로 남고, 일반 깊이 검사를 사용하는 불투명/투명 모델은 손 뒤에 가려진다. 2D HUD는 계속 보인다. 실제 손의 깊이는 사용하지 않는다. 현재 URP Forward renderer의 Depth Priming OFF 구성에서 검증한다. 향후 ZTest Always 모델 셰이더, 별도 후처리 모델 합성, Depth Priming 등 렌더링 구조를 바꾸면 이 검사를 다시 실행해야 한다.

입력/모델은 무료 MIT 및 Apache-2.0 구성이다. 참고 연구 구현의 MIT 고지와 기존 MediaPipe 플러그인의 라이선스·제3자 고지를 `Assets/StreamingAssets/ThirdPartyNotices`에 넣어 빌드에 포함한다. 새로운 상용 SDK나 모델을 추가하지 않는다.

## 설정 및 진단

- PrototypeSettings.handForeground: 기본 켜짐.
- handImageLongEdge: 320, 영상 긴 변 크기.
- handFrameInterval: 0.05초, 처리 중인 작업이 없을 때만 새 영상 획득.
- handMaskMaximumAge: 0.2초. 오래된 결과는 폐기하며 화면 회전/해상도 변화/중단 전에 제출한 결과도 폐기.
- 깊이 진단 패널에 손 인식 상태와 작업 처리 시간이 표시된다.
- ArHandForeground.GestureRecognized는 기존 안정화 규칙을 통과한 가위/바위/보 이벤트를 제공한다. 전투/마법 레시피는 이번 범위가 아니다.
- 현재 게임의 Android 전용 AR CPU 좌표 변환을 사용한다. iOS 연동/배포 지원을 추가한 것으로 간주하지 않는다.

## 검증

`unity command run_script --file AgentScripts/Verification/VerifyHandForeground.cs --entry VerifyHandForeground.Run --format json`

합성 손의 손바닥/손가락 틈, 손 외부 배경, 입력 버퍼 불변, 손 소실, 잘못된 관절, 오래된 마스크, 영상 상하/회전, 실제 URP GPU 렌더링의 불투명/투명 가림과 복구, MediaPipe CPU 작업 스레드의 실제 이미지 추론을 확인한다. CPU 시간은 PC 측정이며 모바일 성능을 보장하지 않는다.

2026-11-06 에디터 검증 결과: 손 전경 15개, 기존 바닥 스캔 53개, 기존 손동작 입력 14개 검사를 통과했다. Unity 재컴파일 오류는 없었다. 실제 사진에 대한 분할 결과도 별도로 확인했다.

Android ARM64 IL2CPP APK 빌드도 성공했다: `Builds/Android/Prototype_Integrated.apk`. BuildReport의 오류 1건은 빌드 중 Pipeline 상태 조회 요청의 main-thread timeout이며, 컴파일 오류가 아니다. 실기기 실행 검증은 하지 않았다.

## 나중에 할 실기기 검증

사용자 요청에 따라 Galaxy Z Fold4 / S25 Ultra 실기기 테스트는 보류했다.

- 손을 편 상태/가위/주먹 및 전환 중 윤곽, 손가락 사이, 좌우 빠른 이동.
- 피부색과 유사한 책상, 어두운 조명, 역광 및 배경 변화.
- 세로/화면 크기 변경, Fold 펼침/접힘, pause/resume, 추적 복구.
- 기존 바닥 스캔/재질 분류와 동시 실행 및 게임판 고정 후 동작.
- 장시간 플레이 처리 지연/발열. 마스크 만료로 가림이 사라지는지 확인.

손이 인식되어 유효 마스크가 존재하는 픽셀은 항상 앞에 놓인다. 인식 실패, 색상 오분할, 영상 지연으로 실제 손 전체가 매 프레임 완벽하게 가려진다고 보장하지 않는다. 이전 마스크를 무한 유지하면 엉뚱한 곳이 가려지므로 시간 제한 후 해제한다.
