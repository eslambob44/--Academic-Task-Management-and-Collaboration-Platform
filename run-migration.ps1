$env:PATH = [System.Environment]::GetEnvironmentVariable("Path","Machine") + ";" + [System.Environment]::GetEnvironmentVariable("Path","User")
cd "D:\programmin\first jorney\Academic Task Management and Collaboration Platform"
docker run --rm --network academictaskmanagementandcollaborationplatform_default `
  -e ConnectionStrings__DefaultConnection="Server=db;Database=AcademicDb;User=sa;Password=YourStrongPass123;TrustServerCertificate=True" `
  -v "${PWD}/Backend:/src" `
  mcr.microsoft.com/dotnet/sdk:9.0 `
  bash -c "dotnet tool install --global dotnet-ef --version 9.0.0 && export PATH=`$PATH:/root/.dotnet/tools && cd /src/api-layer && dotnet ef database update"