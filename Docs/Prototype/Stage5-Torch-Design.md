# 5단계 사전 조사·연동 설계

조사일: 2026-10-14. 범위: 지원 여부 조사, 연동 방식 결정, 실패 처리와 검증 설계. 이 문서는 구현 완료 또는 실제 폰 점등 성공 보고가 아니다. 이번 작업에서는 런타임 코드·씬·설정·APK를 변경하지 않았다.

## 결정

현재 프로젝트에 설치된 AR Foundation 6.6.2와 ARCore XR Plugin 6.6.2는 카메라 torch를 지원한다. 먼저 **ARCameraManager의 공식 API**로 구현한다. 패키지 교체, 별도 Java 플러그인, 두 번째 카메라/AR 세션 생성은 필요하지 않다.

지원 여부는 세 단계로 구분한다.

1. 패키지 구현 지원: 설치된 ARCore provider는 `supportsCameraTorchMode = true`로 등록한다. 코드로 확인 완료.
2. 현재 기기·카메라·세션 지원: 실행 중 `DoesCurrentCameraSupportTorch()`로 확인해야 한다. 아직 폰 검증 전.
3. 실제 점등: 요청 후 `currentCameraTorchMode` 변화와 사용자 눈으로 LED 점등을 확인해야 한다. 아직 폰 검증 전.

`requestedCameraTorchMode = On`을 실행했다는 사실만으로 실제 켜졌다고 표시하지 않는다. 서브시스템이 없을 때 ARCameraManager의 setter는 요청을 전달하지 않고, current getter는 Off를 반환한다. 따라서 null/미실행 상태를 실제 Off 확인으로 취급하지 않는다.

## 확인한 코드와 공식 근거

설치 버전의 소스를 우선 근거로 삼았다. 아래 경로는 프로젝트 루트 기준이며 PackageCache 해시는 패키지 재설치 시 바뀔 수 있다.

| 위치 | 확인 내용 |
|---|---|
| `Packages/manifest.json` | AR Foundation/ARCore 6.6.2 |
| `Library/PackageCache/com.unity.xr.arfoundation@d57b0b4d336a/Runtime/ARFoundation/Camera/ARCameraManager.cs:108` | `requestedCameraTorchMode`, `currentCameraTorchMode`, `DoesCurrentCameraSupportTorch()` |
| `Library/PackageCache/com.unity.xr.arcore@48fb51f3ca76/Runtime/ARCoreCameraSubsystem.cs:139` | provider torch 지원 등록 |
| 위 파일 `:381` | On/Off 요청을 `Feature.CameraTorch`로 전달, native current/support 조회 |
| `Library/PackageCache/com.unity.xr.arfoundation@d57b0b4d336a/Tests/Runtime/CodeSamples/CameraTorchModeSample.cs` | Unity 공식 사용 예제 |
| `Library/PackageCache/com.unity.xr.arfoundation@d57b0b4d336a/Documentation~/features/camera/camera-torch-mode.md` | 세션 구성별 지원 여부 확인 필요 |

외부 공식 자료:

- [Google ARCore flash 가이드](https://developers.google.com/ar/develop/camera/flash/java): AR 세션의 `Config.FlashMode.TORCH`/`OFF`로 제어하며, 미지원 카메라 구성에서는 On 설정이 효과가 없을 수 있다.
- [Android CameraManager](https://developer.android.com/reference/android/hardware/camera2/CameraManager#setTorchMode(java.lang.String,%20boolean)): 일반 `setTorchMode`는 카메라 자원이 사용 중이면 실패할 수 있다. 이 프로젝트에서는 AR Foundation이 소유한 세션을 통해 제어한다.
- [Android CAMERA 권한](https://developer.android.com/reference/android/Manifest.permission#CAMERA): 선택한 설계는 이미 AR에 필요한 CAMERA 권한으로 기존 카메라 세션을 이용한다. 별도의 손전등용 런타임 권한 요청/새 manifest 권한을 추가할 필요는 발견되지 않았다. 생성 APK의 권한은 구현 후 다시 확인한다.

Unity 웹 매뉴얼 6.6 주소는 이번 웹 도구에서 열리지 않아, 설치된 6.6.2 패키지에 함께 제공된 매뉴얼·예제·실제 구현을 직접 확인했다.

## ARCore 직접 요청 가능성

Google의 Java API에는 `session.getConfig()` → `config.setFlashMode(TORCH/OFF)` → `session.configure(config)` 경로가 있다. Unity에서도 native ARCore 구성 변경을 위한 연결 지점은 존재한다.

- `ARCoreSessionSubsystem.beforeSetConfiguration`, `SetConfigurationDirty()`
- `ARCoreBeforeSetConfigurationEventArgs`의 세션·구성
- `ArSession`/`ArConfig`의 native 포인터

이 경로를 사용하려면 Unity가 관리하는 **동일 세션**의 native 구성과 수명을 유지해야 한다. 현재는 공식 provider가 torch를 이미 지원하므로 직접 요청 구현은 하지 않는다. 현재 카메라가 하드웨어적으로 미지원인 경우 직접 요청으로 해결된다고 가정하지 않는다. 이후 실제 재현 로그에서 provider 결함이 확인될 때만 별도 원인 분석 대상으로 삼는다. 네이티브 연결을 컴파일·실행해 검증한 것은 아니다.

## 구현 담당자가 적용할 구조

모든 신규 소스는 `Assets/_Project/Prototype` 안에 둔다.

| 파일/역할 | 작업 |
|---|---|
| 신규 `Scripts/Output/PrototypeTorchOutput.cs` | 공식 ARCameraManager API를 감싸 지원 확인·점등 요청·상태 확인·자동 소등·오류 기록 |
| `Scripts/PrototypeBootstrap.cs` | `arInput.playerCamera.GetComponent<ARCameraManager>()` 연결, 소비된 빛 이벤트와 출력 연결, 새 판/종료 정리 |
| `Scripts/Output/PhoneTestHud.cs` | 손전등 진단 화면 및 실제 폰의 화면 번쩍임·중앙 조준 사각형 추가 |
| `Scripts/PrototypeSettings.cs`, 설정 asset | 점등 길이, 상태 확인 제한시간, 화면 효과 길이, 출력 방식 값을 한 파일에 모음 |
| `Editor` 검사/빌드 도구 | 장치와 분리한 상태 전환 검사, `Prototype_Stage5.apk` 빌드, 기존 4단계 시험 유지 |

TorchOutput은 **Bootstrap 쪽의 계속 활성인 오브젝트**에 둔다. 현재 `boardRoot`는 AR 추적이 끊기면 비활성화되므로, 그 아래에 두면 소등/상태 확인이 중단될 수 있다.

게임 규칙은 기존 `HuntRound.Flash()`를 그대로 사용한다. 이 메서드는 허용된 빛 입력마다 `LightsUsed`를 올리고 남은 횟수를 차감한 뒤 카메라 중앙·거리 판정을 한다. 실제 LED 성공 여부는 이 판정과 분리한다.

출력은 처리 후의 빛 소비 증가를 확인해 한 번만 실행한다. 버튼 클릭만 보고 LED를 켜면 준비 화면/횟수 0/무시된 입력에서도 켜질 수 있다. 새 판에서는 소비 기준을 새 Round에 맞춰 초기화하여 과거 사용을 재생하지 않는다. 같은 프레임 여러 소비가 있더라도 게임 소비/출력 요청 수를 잃지 않게 처리하고, 물리 점등은 겹치면 합칠 수 있으나 종료 시각을 무한 연장하지 않는다.

### 제안 상태 흐름

`대기 → 켜기 요청 → 켜짐 확인 → 짧게 유지 → 끄기 요청 → 꺼짐 확인 → 대기`

- 시작 전: ARCameraManager·서브시스템 존재/실행, CAMERA 권한, 세션 상태, 현재 카메라 torch 지원을 확인한다. 초기화 대기를 미지원으로 영구 저장하지 않는다.
- 켜기: `requestedCameraTorchMode = XRCameraTorchMode.On`.
- 확인: `currentCameraTorchMode == On`을 관찰한다. 제안 요청 제한시간은 1초이며 실측 전 임시 설정이다.
- 유지: 실제 On 확인 후 0.25초를 제안한다. 확인용 긴 점등 버튼은 2초 후 자동 소등한다. 숫자는 최종 기획 확정값이 아닌 테스트 시작값이다.
- 끄기: Off를 요청하고 현재 상태를 확인한다. Off 확인 전 다음 점등을 시작하지 않는다. 꺼짐을 확인하지 못하면 그 상태와 오류를 표시하고 신규 점등을 막는다.
- 시간 기준: `Time.realtimeSinceStartupAsDouble` 등 비배율 시간. 게임 시험 정지/`timeScale = 0`이어도 소등이 진행되어야 한다.
- 미지원/예외/On 확인 시간 초과: Off를 요청하고 화면 효과로 대체한다. 게임 빛 소비와 만회 판정은 되돌리거나 다시 실행하지 않는다.
- 추적 상실·앱 포커스/일시정지·컴포넌트 비활성·새 판: 대기 중 점등을 취소하고 가능한 즉시 Off 요청. 서브시스템이 사라졌으면 소등 의도를 유지해 복귀 시 새 점등보다 Off를 먼저 처리한다. 오래된 요청을 복귀 후 재생하지 않는다.
- 결과 화면으로 넘어가는 마지막 빛 사용도 화면 피드백을 남기며, LED가 켜졌다면 제한된 펄스가 끝나면 Off가 되게 한다. 게임 종료 때문에 무기한 켜진 상태가 남아서는 안 된다.
- 재시도는 명시적인 시험 버튼 또는 새 세션에서 한다. 매 프레임 실패 요청을 반복하지 않는다. 요청 세대 번호/단일 상태 머신으로 이전 타이머가 새 요청을 끄는 문제를 방지한다.

### 화면 효과 연결 시 주의

현재 `PrototypeAudioOutput.PresentCues()`가 `FlashPulse`를 만들고 `PrototypeHud`가 PC 화면에 그린다. Android는 이 HUD를 끄고 `PhoneTestHud`를 사용하지만, PhoneTestHud는 아직 `FlashPulse`를 그리지 않는다. 중앙 빛 판정 사각형도 PC HUD에만 있다.

5단계에서는 폰 HUD에도 화면 번쩍임과 `Round.CanHitLight(Round.Player)`에 따른 중앙 표시를 연결해야 한다. 효과의 타이머/렌더링이 소리 출력 오브젝트 또는 boardRoot 비활성화에 종속되지 않게 공유 출력으로 정리한다. 조준 판정을 실제 LED 점등/화면 밝기로 바꾸지 않는다.

## 진단 화면과 확인 기준

시험 버튼: 짧은 점등 / 2초 확인 점등 / 즉시 끄기 / 화면 효과만. 진단 버튼은 게임 빛 횟수를 소비하지 않는다. 게임의 빛 버튼은 기존대로 소비한다. 둘을 명확하게 구분한다.

진단 표시: CAMERA 권한, AR 세션/추적 상태, 카메라 실행 여부, provider 지원, 현재 카메라 지원, requested/current, On·Off 확인 지연, 시간 초과/예외, 마지막 소등 이유. LED 상태 확인은 화면 밝기로 대체하지 않는다.

폰 체크리스트:

1. AR 카메라 영상이 움직이는 상태에서 긴 점등을 눌러 후면 LED가 실제 켜졌다가 약 2초 후 꺼지는지 확인.
2. 짧은 점등을 10회 반복하고 실제 점등·자동 소등·확인 지연을 기록. 눌렀는데 LED가 안 켜진 경우와 API가 On을 보고한 경우를 따로 기록.
3. 굴/앵커를 배치한 뒤 점등 전후 카메라 영상, 추적 상태, 굴 위치가 유지되는지 확인. 밝기 변화만으로 추적 성공을 판정하지 않는다.
4. 점등 중 즉시 끄기, 홈 화면 이동/복귀, 잠금/해제, 추적 상실·복귀를 시험. 불이 남거나 과거 점등 요청이 다시 실행되지 않아야 한다.
5. 화면 효과만 선택해 LED 없이 번쩍임과 중앙 조준 표시가 보이는지 확인.
6. 게임에서 빛 성공/빗나감/마지막 1회/0회를 시험. 출력 방식과 무관하게 소비·60% 숨 회복·결과 규칙이 같아야 한다.
7. 카메라 권한 거부 또는 세션 초기화 실패 시 잘못된 점등 성공 표시 없이 안내가 나오는지 확인.

자동 검사 범위: 상태 확인 지연·On/Off 시간 초과·미지원·장치 분리·반복 입력·정지/복귀·새 판에서 이전 요청 미재생·빛 소비 1회당 출력 요청 연결. 실제 하드웨어와 AR 추적은 폰에서만 검증한다.

## 인계 및 완료 범위

현재 조사 결과 구현 경로는 명확하다. 다음 구현·진단 화면·APK 작업은 **솔 · 라이트**로 시작할 수 있다. 공식 API를 사용해도 실제 폰에서 실패하거나 native 연동이 필요하다는 근거가 생기면 해당 원인 분석은 **아스트라 · 미디엄**으로 전환한다.

이번 조사에서 손전등 런타임 오류를 재현한 것은 없다. 따라서 오류를 수정했다거나 실제 LED 동작이 검증되었다고 보고하지 않는다. 새로 만든 파일은 이 설계서뿐이며, 4단계의 미커밋 변경은 그대로 보존한다. 5단계 APK와 실제 폰 결과가 나온 뒤 사용자에게 실제 손전등/화면 효과 중 최종 연출 방식을 묻는다.
