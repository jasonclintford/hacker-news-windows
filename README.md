# Hacker News Windows

Clean WinUI 3 Windows port of:
`https://github.com/IronsideXXVI/Hacker-News`

This repository is prepared for GitHub publishing with:
- source code in a clean `src/` layout
- no build output / temp logs / local runtime cache checked in
- single-executable release artifact included under `release/`

## Repository Layout

- `src/HackerNews.Windows/` - application source
- `release/HackerNews.Windows-single-exe-win-x64.zip` - distributable single EXE build
- `.github/workflows/release.yml` - GitHub Release automation
- `scripts/publish-single-exe.ps1` - local release packaging helper

## Build

```powershell
dotnet restore .\src\HackerNews.Windows\HackerNews.Windows.csproj
dotnet build .\src\HackerNews.Windows\HackerNews.Windows.csproj -p:Platform=x64
dotnet run --project .\src\HackerNews.Windows\HackerNews.Windows.csproj -p:Platform=x64
```

## Local Release Build (Single EXE)

```powershell
.\scripts\publish-single-exe.ps1
```

This updates:
- `release/HackerNews.Windows-single-exe-win-x64.zip`
- `release/SHA256SUMS.txt`

## Runtime Notes

- Requires Windows x64.
- WebView2 Runtime must be installed (normally present on modern Windows).
