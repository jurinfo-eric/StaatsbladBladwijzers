# Compileren

Gebruik Windows x64 met de .NET 8 SDK. Open een terminal in de map met het .csproj-bestand en voer uit:

```powershell
dotnet restore StaatsbladBladwijzers.csproj
dotnet publish StaatsbladBladwijzers.csproj -c Release -r win-x64 --self-contained true
```

De verwachte uitvoermap is `bin/Release/net8.0-windows/win-x64/publish/`. Het project is ingesteld op een gecomprimeerd zelfstandig EXE-bestand. De aangeleverde projectversies bevatten jokertekens; voor een reproduceerbare build moeten de exacte oorspronkelijke NuGet-versies worden vastgelegd. Deze instructies zijn niet getest in Windows.
