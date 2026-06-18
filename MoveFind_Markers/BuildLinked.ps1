# Set Working Directory
Split-Path $MyInvocation.MyCommand.Path | Push-Location
[Environment]::CurrentDirectory = $PWD

Remove-Item "$env:RELOADEDIIMODS/MoveFind_Markers/*" -Force -Recurse
dotnet publish "./MoveFind_Markers.csproj" -c Release -o "$env:RELOADEDIIMODS/MoveFind_Markers" /p:OutputPath="./bin/Release" /p:ReloadedILLink="true"

# Restore Working Directory
Pop-Location