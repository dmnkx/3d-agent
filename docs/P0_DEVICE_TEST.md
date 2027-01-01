# P0 기기 확인

아직 어느 기기에서도 실행하지 않았습니다. 확인한 칸만 결과를 적습니다.

## 자동 점검

창 전환을 20회 왕복하고 결과를 `p0-selftest.json`에 저장한 뒤 종료합니다. 약 20초 걸립니다.

Windows:

```
Alice.exe -p0-selftest -vrm "C:\경로\모델.vrm"
```

macOS:

```
Alice.app/Contents/MacOS/Alice -p0-selftest -vrm "/경로/모델.vrm"
```

결과 파일의 위치는 Unity의 `Application.persistentDataPath`입니다. Windows는 `%USERPROFILE%\AppData\LocalLow\Alice\Alice`입니다.

항상 위, 창 크기, 창 위치, 세션 유지를 검사합니다. 배경이 실제로 투명한지는 눈으로 봐야 합니다.

## 직접 확인

| 항목 | Windows x64 | Mac M1 |
|---|---|---|
| 빌드와 실행 | | |
| 자동 점검 통과 | | |
| VRM 1.0 로딩, 재질과 머리카락 | | |
| VRM 0.x 로딩, 재질과 머리카락 | | |
| 눈 깜빡임, 표정 버튼, 시선 | | |
| 상주 모드의 배경이 투명함 | | |
| 투명한 곳의 클릭이 뒤 창으로 감 | | |
| 아바타를 끌어 창을 옮김 | | |
| 다른 앱이 앞에 있을 때 복구 키 동작 | | |
| 보조 모니터와 화면 배율 125~200% | | |
| 잘못된 파일을 넣어도 기존 아바타 유지 | | |
