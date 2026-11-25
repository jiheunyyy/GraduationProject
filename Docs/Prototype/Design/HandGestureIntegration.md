# 손동작 마법 입력 기반

2026-11-06. 기반 구현은 라이브러리 설치, 픽셀 입력 API, 가위바위보 입력 안정화다. 후속 작업에서 Android AR 카메라 입력과 손 전경 가림을 연결했다. 구성·검증 범위는 [손 전경 가림](../Archive/2026-11-06-hand-foreground.md)을 참고한다. 현재 일반몹·보스 공통 전투 입력에 연결되어 있다. [공통 전투 구조](Shared-Monster-Combat.md)를 참고한다.

## 의존성과 지원 범위

- MediaPipeUnityPlugin **0.16.3**, MediaPipe Tasks Gesture Recognizer 사용.
- 배포 원본: https://github.com/homuler/MediaPipeUnityPlugin/releases/tag/v0.16.3
- 원본 tarball을 `Packages/ThirdParty/com.github.homuler.mediapipe-0.16.3.tgz`에 보관하고 manifest에서 참조한다. `.gitattributes`에 Git LFS 규칙을 추가했다. 다른 작업 환경에서도 LFS 실제 파일을 받아야 한다.
- tarball SHA-256: `cc3e77a219e0b99618ae3be64c31a566197deedc69c1e136acf52d65d7cf2e79`.
- Windows CPU, Android ARM64, iOS용 네이티브 라이브러리가 배포본에 포함된다. 이번에는 Windows 에디터 추론만 검증했다. 모바일 양쪽 실기기 동작을 검증했다는 의미는 아니다.
- Android 빌드 후처리에서 Unity에 설정된 NDK의 `libc++_shared.so`를 Gradle 프로젝트에 포함한다. ARM64 외 타깃은 명시적으로 빌드 오류를 낸다.
- iOS framework의 upstream importer는 iOS 포함·임베드가 설정돼 있다. Mac/Xcode에서 실제 프로젝트 생성·링크·서명·기기 실행 검증이 남아 있다.
- 패키지 라이선스와 제3자 고지는 원본 tarball의 `LICENSE.md`, `Third Party Notices.md`에 포함돼 있다.

## 모델과 입력

모델은 동일 배포본의 `PackageResources/MediaPipe/gesture_recognizer.bytes`를 프로젝트 `Resources/HandTracking/gesture_recognizer.bytes`로 복사했다. 모델 SHA-256: `d48562f535fd4ecd3cfea739d9663dd818eeaf6a8afb1b5e6f8f4747661f73d9`.

`MediaPipeGestureDetector`는 RGB24/RGBA32 픽셀과 증가하는 밀리초 타임스탬프를 받아 CPU 추론한다. 카메라를 새로 열지 않으며, 한 인스턴스에 동시에 호출하면 안 된다. 입력 픽셀은 반환 시점까지 살아 있어야 한다. 영상은 위에서 아래로 행이 이어지는 방향이어야 하며, 회전은 `rotationDegrees`에 전달한다.

`HandGestureInput`은 `Closed_Fist → 바위`, `Open_Palm → 보`, `Victory → 가위`로 매핑한다. 신뢰도 0.7 이상, 유지 0.25초가 기본이다. 같은 포즈를 계속 유지해도 토큰은 한 번만 발생한다. 같은 포즈를 다시 입력하려면 0.15초 이상 해제해야 한다. 0.3초 초과의 입력 공백은 안정화 상태를 초기화한다. 알 수 없는 제스처는 마법 입력으로 쓰지 않는다.

검증 명령:

```powershell
unity command run_script --file AgentScripts/Verification/VerifyHandGestures.cs --entry VerifyHandGestures.Run --format json
```

포즈 안정화, 반복 방지, 카메라 공백, 모델 로드, 양쪽 모바일 플러그인 파일 존재, upstream 엄지 사진의 실제 네이티브 추론을 검사한다. 가위바위보 인식률 자체는 실기기 평가가 필요하다.

## 다음 구현 순서

1. Android ARCameraManager의 후면 CPU 영상 → 별도 손 인식 작업 연결 완료. WebCamTexture로 카메라를 중복 점유하지 않는다. 실제 기기에서 회전·반전, 처리 지연, pause/resume 검증이 남아 있다.
2. 한 손은 폰을 잡고 다른 손으로 가위바위보를 입력하는 진단 화면. AR 추적과 조준을 유지한 채 두 플랫폼에서 실측한다.
3. 손모양 토큰 시퀀스 → 마법 레시피 매칭. 시간 제한·실패·재시도·동일 포즈 반복 규칙을 확정한다.
4. 포획 성공 → 전투 단계. 십자선 명중, HP, 승패, 경험치·레시피·재료 보상.
5. 몬스터·마법 도감, 레벨 해금·위력, 방어구와 아이템 제작.
6. 보스 부위 파괴, 공격 방향 반대 카메라 회피, 속성 상성 1.5/1/0.5배.

## 사용자가 제안한 확장 방향

- 포획 후 전투에서 HP를 0으로 만들어 토벌 보상 획득. 패배하면 토벌 실패.
- 필드 색의 과반에 따라 몬스터 결정. **미측정 기본값·보간값을 실측 색과 같은 표로 세지 않도록** 선정 규칙이 필요하다. 과반이 없는 경우도 정해야 한다.
- 두더지를 다양한 몬스터로 바꿀지는 아직 기획 선택 사항이다.
- 아이템 예: 몬스터 정지, 위치 10초 공개. 재료로 제작한다.
- 음성 놀래키기 안내를 몬스터를 놀라게 하는 주문 표현으로 변경할 계획이다.
- 몬스터·마법·아이템 종류, 레시피, 보상 수치는 아직 구현하거나 확정하지 않았다.

## 발열과 가림 품질 1단계 (2026-11-26)

폰에서 재지 않고 코드 기준으로 넣은 변경이다. 효과와 부작용은 기기에서 확인해야 한다.

- **전투에서만 실행**: 손동작은 전투(마법 입력)와 개발자 시험 화면에서만 읽는다. 탐험 중에는 손 인식과 손 가림을 쉰다(`ArHandForeground.Wanted`). 탐험의 가림은 ARCore 깊이 가림(`arOcclusion`)이 그대로 맡는다.
- **손이 없으면 느리게**: 1초 동안 손이 안 보이면 인식 간격을 `handIdleFrameInterval`(0.15초)로 늘리고, 손이 보이면 `handFrameInterval`(0.05초)로 돌아온다.
- **버퍼 재사용**: 영상·마스크·관절 버퍼를 프레임마다 새로 만들지 않는다. `HandForegroundMask.Build`가 돌려주는 배열은 다음 `Build`까지만 유효하다.
- **팔뚝**: 손목 뒤(중지 뿌리에서 손목으로 가는 방향)로 손바닥 길이의 3배, 폭은 손바닥 폭 정도인 띠 안에서 손과 이어진 같은 색을 따라간다(`handForearm`). MediaPipe는 손목 뒤의 점을 주지 않아서 이전에는 범위 밖이었다. 색이 다른 소매는 가려지지 않는다.
- **밀어 그리기**: 최근 두 결과의 손 중심으로 속도를 구해, 마스크가 늦은 시간만큼 손이 간 쪽으로 옮겨 그린다(`handMotionPrediction`, 0이면 끔. 화면의 12%까지, 느린 떨림은 무시).
- 남은 것(2단계): 영상 축소·회전을 네이티브 변환에 맡기기, 마스크 계산의 Burst 컴파일, Lab 대신 카메라 색차 값 사용. PC에서 마스크 한 장에 약 20ms가 걸렸다(검증 스크립트의 한 번 측정, 첫 호출 포함).
