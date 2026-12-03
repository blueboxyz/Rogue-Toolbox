# Builds the downloadable RogueToolbox.exe into release\: one file, no .NET install needed, updates itself.
# The workflow in .github runs this for each version tag.
param([string] $Version = '1.0.0')
$ErrorActionPreference = 'Stop'
dotnet publish "$PSScriptRoot\RogueToolbox.csproj" -c Release -r win-x64 --self-contained -o "$PSScriptRoot\release" -nologo -v quiet `
    -p:PublishSingleFile=true -p:IncludeAllContentForSelfExtract=true -p:EnableCompressionInSingleFile=true `
    -p:DebugType=none -p:SelfUpdate=true "-p:Version=$Version"
exit $LASTEXITCODE
