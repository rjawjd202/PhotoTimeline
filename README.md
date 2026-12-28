# PhotoTimeline

사진을 촬영한 순서대로 늘어놓고, 찍은 곳을 지도에서 보여 주는 Windows 앱입니다. 촬영 순서대로 파일 이름을 붙여 복사하거나 바꿀 수도 있습니다.

![사진 목록과 지도](docs/screenshot.png)

예시 사진은 직접 만든 그림이고, 위치는 서울 도심의 임의 좌표입니다.

## 설치

1. [Releases](https://github.com/rjawjd202/PhotoTimeline/releases)에서 `PhotoTimeline-버전-win-x64.zip`을 받습니다.
2. 압축을 풀고 `PhotoTimeline.exe`를 실행합니다. .NET은 따로 설치하지 않아도 됩니다.

실행 파일에 코드 서명이 없어 처음 실행할 때 Windows SmartScreen 경고가 나올 수 있습니다. 받은 파일이 맞는지는 함께 올린 SHA-256 값으로 확인할 수 있습니다.

```powershell
Get-FileHash .\PhotoTimeline-0.1.0-win-x64.zip -Algorithm SHA256
```

- 64비트 Windows 10 · 11
- 지도를 보려면 인터넷 연결과 [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/)이 필요합니다. Windows 11에는 들어 있습니다. 없어도 목록과 내보내기는 쓸 수 있습니다.
- HEIC · AVIF 사진의 미리보기는 Windows에 해당 코덱이 설치되어 있어야 나옵니다.

## 사용

- 사진을 창에 끌어 놓거나 **사진 추가**를 누릅니다.
- 목록에서 사진을 고르면 지도가 찍은 곳으로 이동합니다.
- **내보내기**로 촬영 순서대로 이름을 붙여 다른 폴더에 복사하거나, 원본 파일의 이름을 바꿉니다. 원본 이름 변경은 앱에서 되돌릴 수 없습니다.

## 개인정보

- 사진 파일은 어디로도 전송하지 않습니다.
- 지도는 처음에 꺼져 있습니다. **지도 켜기**를 누르면 사진을 찍은 곳 주변의 지도를 OpenStreetMap 서버에서 받아 오며, 이때 서버가 IP 주소와 그 주변 위치를 알 수 있습니다.
- 지도를 켠 선택은 이 PC의 `%LocalAppData%\PhotoTimeline`에 저장되고, **지도 끄기**로 언제든 끌 수 있습니다.

## 빌드

.NET 10 SDK가 설치된 Windows에서 실행합니다.

```powershell
dotnet build .\PhotoTimeline.App.csproj -c Release
dotnet test .\tests\PhotoTimeline.Tests
powershell -ExecutionPolicy Bypass -File .\scripts\Publish-Release.ps1
```

마지막 명령은 배포용 ZIP과 SHA-256 파일을 `artifacts` 폴더에 만듭니다.

## 라이선스

[MIT](LICENSE). 함께 쓰는 소프트웨어의 라이선스는 [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt)에 있습니다. 지도 데이터는 © [OpenStreetMap](https://www.openstreetmap.org/copyright) contributors입니다.
