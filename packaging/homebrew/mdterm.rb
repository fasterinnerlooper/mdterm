class Mdterm < Formula
  desc "Render Markdown files beautifully in the terminal"
  homepage "https://github.com/fasterinnerlooper/mdterm"
  url "https://github.com/fasterinnerlooper/mdterm/archive/refs/tags/vVERSION_PLACEHOLDER.tar.gz"
  sha256 "SHA256_PLACEHOLDER"
  license "MIT"

  depends_on "dotnet@9" => :build

  def install
    runtime_id = if OS.mac? && Hardware::CPU.arm?
      "osx-arm64"
    elsif OS.mac?
      "osx-x64"
    elsif Hardware::CPU.arm?
      "linux-arm64"
    else
      "linux-x64"
    end

    # global.json pins a 9.0.3xx SDK; Homebrew's source-built dotnet@9 is 9.0.1xx,
    # and rollForward cannot go down a feature band.
    rm "global.json"

    system "dotnet", "publish", "MdTerm.csproj",
      "-c", "Release",
      # Self-contained single file: a framework-dependent apphost would need
      # its DLLs alongside and a .NET runtime at run time (dotnet@9 is build-only).
      "--self-contained", "true",
      "-p:PublishSingleFile=true",
      "-r", runtime_id,
      "-o", "./bin/install"

    bin.install "bin/install/mdterm"
  end

  test do
    assert_match "mdterm", shell_output("#{bin}/mdterm --version")
  end
end
