SOLUTION = Gelyn.slnx
MAIN_PROJECT = ./src/Gelyn
BENCHMARK_PROJECT = ./src/Gelyn.Benchmarks

# A 32-bit make sees x86 and finds the host architecture in PROCESSOR_ARCHITEW6432.
ifeq ($(OS),Windows_NT)
PLATFORM = win
ifneq ($(filter ARM64,$(PROCESSOR_ARCHITECTURE) $(PROCESSOR_ARCHITEW6432)),)
ARCHITECTURE = arm64
else
ARCHITECTURE = x64
endif
else
UNAME_S = $(shell uname -s)
UNAME_M = $(shell uname -m)

ifeq ($(UNAME_S),Darwin)
PLATFORM = osx
else ifeq ($(UNAME_S),Linux)
PLATFORM = linux
else
PLATFORM = win
endif

ifneq ($(filter $(UNAME_M),arm64 aarch64),)
ARCHITECTURE = arm64
else
ARCHITECTURE = x64
endif
endif

# Without SHELL, make on Windows runs recipes with any sh.exe on PATH, such as Git's.
ifeq ($(PLATFORM),win)
SHELL := cmd.exe
BINARY = gelyn.exe
CLEAR = cls
NULL = nul
DELETE_PACKAGES = if exist artifacts\nupkg del /q artifacts\nupkg\Gelyn*.nupkg
else
BINARY = gelyn
CLEAR = clear
NULL = /dev/null
DELETE_PACKAGES = rm -f artifacts/nupkg/Gelyn*.nupkg
endif

# Native AOT cannot cross-compile between operating systems, so the host decides the runtime.
# Override the architecture alone, as in `make publish RID='$(PLATFORM)-arm64'`, to pick another identifier
# Gelyn.csproj targets. The quotes keep the shell from expanding $(PLATFORM) before make does.
RID ?= $(PLATFORM)-$(ARCHITECTURE)

GELYN = $(MAIN_PROJECT)/bin/Release/net11.0/$(RID)/publish/$(BINARY)

ifeq ($(PLATFORM),win)
GELYN := $(subst /,\,$(GELYN))
endif

# Absent rather than zero, which the serve command rejects as a reload loop.
REFRESH = $(if $(refresh),--refresh $(refresh))

# The site to build
project ?= docs

# Comma-separated test categories to run, such as integration,meta; all when unset.
COMMA := ,
CATEGORY_SEPARATOR := )|(Category=
TEST_FILTER = $(if $(categories),--treenode-filter "/*/*/*/*[(Category=$(subst $(COMMA),$(CATEGORY_SEPARATOR),$(categories)))]")

# A glob over benchmark names, such as *FrontMatter*. Without one, the benchmarks are listed and none runs.
BENCH_FILTER = $(if $(pattern),--filter "$(pattern)",--list flat)

# A folder below artifacts/benchmarks for the reports, such as base-1, which keeps the runs of a comparison apart.
BENCH_ARTIFACTS = artifacts/benchmarks$(if $(out),/$(out))

# A job (dry, short, medium, long, tuned). Unset, the default job runs. BenchmarkDotNet knows no tuned job, so tuned
# passes the options that give the default job 15 to 20 iterations of 250 ms.
BENCH_TUNED = --iterationTime 250 --minIterationCount 15 --maxIterationCount 20
BENCH_JOB = $(if $(filter tuned,$(job)),$(BENCH_TUNED),$(if $(job),--job $(job)))

BENCH_OPTIONS = --artifacts $(BENCH_ARTIFACTS) $(BENCH_JOB)

SITE_CONFIG = ./$(project)/gelyn.json

# Succeeds whether or not the tool is installed.
UNINSTALL_TOOL = dotnet tool uninstall --global Gelyn >$(NULL) 2>&1 || exit 0

setup:
	: local tools, and the git hooks one of them installs
	dotnet tool restore
	dotnet tool run husky install

	: restore project packages
	dotnet restore $(SOLUTION)

	: enforced git settings
	git config --local commit.gpgsign true
	git config --local tag.gpgsign true
	git config --local fetch.prune true

build:
	dotnet build $(SOLUTION) --configuration Release --no-restore

test: build
	dotnet test --solution $(SOLUTION) --configuration Release --no-build $(TEST_FILTER)

bench:
	dotnet run --project $(BENCHMARK_PROJECT) --configuration Release -- $(BENCH_FILTER) $(BENCH_OPTIONS)

publish:
	dotnet publish $(MAIN_PROJECT) --runtime $(RID)

install:
	: the pointer package and the one for RID, with no leftover higher version beside them for --prerelease to prefer
	$(DELETE_PACKAGES)
	dotnet pack $(MAIN_PROJECT)
	dotnet pack $(MAIN_PROJECT) --runtime $(RID)

	: an installed copy of the same version would count as up to date, so it goes first
	$(UNINSTALL_TOOL)
	dotnet tool install --global Gelyn --prerelease

uninstall:
	$(UNINSTALL_TOOL)

gelyn: publish
ifeq ($(serve),true)
	$(GELYN) serve --config $(SITE_CONFIG) --launch-browser $(REFRESH)
else
	$(GELYN) build --config $(SITE_CONFIG)
endif

# Rasterized at four times the target size, so the downscale smooths the edges. Without the time chunks, an
# unchanged image is an unchanged file.
icon:
	magick -background none -density 384 assets/gelyn-icon-black.svg -resize 128x128 -define png:exclude-chunks=date,time PNG32:assets/gelyn-icon.png

lint:
	dotnet format $(SOLUTION)

clean: uninstall
	dotnet clean
	dotnet clean --configuration Release
	@$(CLEAR)

.PHONY: setup build test bench publish install uninstall gelyn icon lint clean

$(V).SILENT:
