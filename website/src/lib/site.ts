const version = "0.11.0"
const repo = "https://github.com/ZaidaanArd/Aster"

export const SITE = {
  version,
  installerSize: "49 MB",
  repo,
  // The installer attached to the GitHub release, so the buttons download it
  // straight away. Bump `version` once the next release is up.
  download: `${repo}/releases/download/v${version}/Aster-Setup-${version}.exe`,
  photoCredit:
    "https://commons.wikimedia.org/wiki/File:Utah_Dunes_Landscape_-_West_Desert_District.jpg",
}

/** Shared page width and gutters. */
export const CONTAINER = "mx-auto w-full max-w-6xl px-4 sm:px-6 lg:px-8"
