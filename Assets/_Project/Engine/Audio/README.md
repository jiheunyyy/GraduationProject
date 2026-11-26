# 게임 소리

원본은 저장소 루트 `효과음/`(다운로드한 mp3, 수정하지 않음)에 있고, 이 폴더의 WAV는 원본을 손질한 결과입니다.
다시 만들 때: `unity command run_script --file AgentScripts/Setup/PrepareSounds.cs --entry PrepareSounds.Apply`
(손질 후 `Settings/PrototypeSettings.asset`에 자동 연결)

손질 내용: 모노 변환 · 앞뒤 무음 제거 · 이동음은 4.7초 이하로 고르게 자르고 이음새를 0.3초 교차 페이드 · 이동음 6개를 평균 -24dBFS로 맞춤(튀는 소리는 부드럽게 눌러 줌) · 효과음은 -20dBFS 근처, 끝 30ms 페이드.

| 파일 | 원본 | 용도 | 재생 |
|---|---|---|---|
| move_earth.wav | 흙 | 흙(짙은 갈색) 위 이동 | 3D 반복 |
| move_sand.wav | 모래 | 모래(노랑) 위 이동 | 3D 반복 |
| move_grass.wav | 풀 | 풀(초록 계열) 위 이동 | 3D 반복 |
| move_stone.wav | 돌 | 돌(흰색·회색·검정) 위 이동 | 3D 반복 |
| move_wood.wav | 나무 | 나무(빨강·분홍·마루·원목) 위 이동 | 3D 반복 |
| move_water.wav | 물 | 물(하늘·파랑·남색·보라) 위 이동 | 3D 반복 |
| burrow_emerge.wav | 굴 | 두더지가 굴 밖으로 나올 때, 나온 굴 위치에서 | 3D 한 번 |
| ui_startle.wav | 놀람 | 두더지가 놀랐을 때(! 표시) | 2D |
| ui_success.wav | 성공 | 덫 포획 성공 | 2D |
| ui_failure.wav | 실패 | 실패 | 2D |
| ui_flash.wav | 손전등 | 손전등 사용 | 2D |

이동음과 굴 소리는 같은 거리 규칙(가까울수록 크게)과 Steam Audio HRTF 방향을 씁니다. 진동은 이동음의 거리 음량만 따르며 재질별 패턴은 게임에서 쓰지 않습니다.
새 원본으로 바꾸려면 같은 이름의 mp3를 `효과음/`에 넣고 위 명령을 다시 실행합니다.
