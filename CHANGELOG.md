# Changelog

## [1.6.0](https://github.com/fasterinnerlooper/mdterm/compare/v1.5.0...v1.6.0) (2026-12-14)


### Features

* draw images with Kitty, iTerm2 and Sixel graphics so chafa is optional ([#100](https://github.com/fasterinnerlooper/mdterm/issues/100)) ([ece322c](https://github.com/fasterinnerlooper/mdterm/commit/ece322c1cc750101613799afc17f5c117f050694))
* draw mermaid diagrams as sixel or kitty pictures ([#92](https://github.com/fasterinnerlooper/mdterm/issues/92)) ([7c55613](https://github.com/fasterinnerlooper/mdterm/commit/7c556139d2638ff69db18f965355b55507e9deb0))
* read the document from stdin ([#99](https://github.com/fasterinnerlooper/mdterm/issues/99)) ([c5becaa](https://github.com/fasterinnerlooper/mdterm/commit/c5becaa6e552e184990ba29600eeb667684480a1))


### Bug Fixes

* **aur:** build mdterm from source ([#113](https://github.com/fasterinnerlooper/mdterm/issues/113)) ([5cbd697](https://github.com/fasterinnerlooper/mdterm/commit/5cbd697526e4aedbc9ff6e132a37ce0891108c1d))
* render definition lists, hard breaks and inline script text correctly ([#115](https://github.com/fasterinnerlooper/mdterm/issues/115)) ([7b5cfd6](https://github.com/fasterinnerlooper/mdterm/commit/7b5cfd69f1b99d2a4b52783ebee1988fc3b005b3))
* run without ICU on Alpine, slim containers and Linuxbrew ([#110](https://github.com/fasterinnerlooper/mdterm/issues/110)) ([9eed095](https://github.com/fasterinnerlooper/mdterm/commit/9eed095750606e37e81ad1368dc4a2d47d9a3bf4))


### Performance Improvements

* trim release binaries, archives ~32 MB to ~7.5 MB ([#106](https://github.com/fasterinnerlooper/mdterm/issues/106)) ([7690def](https://github.com/fasterinnerlooper/mdterm/commit/7690def2ae579333cd7f192264c0375a97232e77))


### Dependencies

* Bump AngleSharp, Microsoft.NET.Test.Sdk and xunit.runner.visualstudio ([#109](https://github.com/fasterinnerlooper/mdterm/issues/109)) ([12d98f4](https://github.com/fasterinnerlooper/mdterm/commit/12d98f480bb062e19d9079e6beef28ef9642548f))

## [1.5.0](https://github.com/fasterinnerlooper/mdterm/compare/v1.4.0...v1.5.0) (2026-12-12)


### Features

* caption drawn images with their alt text and link target ([#96](https://github.com/fasterinnerlooper/mdterm/issues/96)) ([55cb056](https://github.com/fasterinnerlooper/mdterm/commit/55cb0563da97e3a3b76e3f4c72bdb11873b7407e))
* draw mermaid diagrams as text via merman-cli ([#91](https://github.com/fasterinnerlooper/mdterm/issues/91)) ([1663468](https://github.com/fasterinnerlooper/mdterm/commit/1663468b33225a7c7682628f61cd7f86f9c82afc))
* publish mdterm as a .NET global tool on nuget.org ([#102](https://github.com/fasterinnerlooper/mdterm/issues/102)) ([14bea6f](https://github.com/fasterinnerlooper/mdterm/commit/14bea6f7b0fca109a9667bf7e7359c772bdd0055))
* release win-arm64, linux-arm64 and linux-musl builds ([#103](https://github.com/fasterinnerlooper/mdterm/issues/103)) ([78a6443](https://github.com/fasterinnerlooper/mdterm/commit/78a64433610fdb4a2a2d07a3dfc13dd0dd05cd7c))
* render $...$ and $$...$$ math as Unicode text ([#98](https://github.com/fasterinnerlooper/mdterm/issues/98)) ([d6c62e7](https://github.com/fasterinnerlooper/mdterm/commit/d6c62e7ee728f7161bb952b352a86955117584cb))


### Bug Fixes

* keep LESSCHARSET when LESS is set; document renderer-not-viewer scope ([#104](https://github.com/fasterinnerlooper/mdterm/issues/104)) ([62a3576](https://github.com/fasterinnerlooper/mdterm/commit/62a3576d72f431a7b3173779f946aec3ec1443ef))
* no default pager on Windows; keep pager paths with spaces whole ([#95](https://github.com/fasterinnerlooper/mdterm/issues/95)) ([617f7e4](https://github.com/fasterinnerlooper/mdterm/commit/617f7e45e1e6989b3f8b7e1371805d2a0a868556))
* warn once when chafa or merman-cli can't take mdterm's options ([#97](https://github.com/fasterinnerlooper/mdterm/issues/97)) ([f539400](https://github.com/fasterinnerlooper/mdterm/commit/f5394008489c4f44ec540619c351c0f633158a41))

## [1.4.0](https://github.com/fasterinnerlooper/mdterm/compare/v1.3.7...v1.4.0) (2026-12-06)


### Features

* render standalone images in the terminal via chafa ([#77](https://github.com/fasterinnerlooper/mdterm/issues/77)) ([f83cc66](https://github.com/fasterinnerlooper/mdterm/commit/f83cc664db5b2623d809cedb81f6a8f2514b4cdb))


### Bug Fixes

* balance markup across line breaks in lists and quotes; clean render errors ([#84](https://github.com/fasterinnerlooper/mdterm/issues/84)) ([1703f95](https://github.com/fasterinnerlooper/mdterm/commit/1703f95e629e111eebe34a8c6903f9ed54db4e7b))
* **chocolatey:** add copyright and iconUrl to nuspec ([#88](https://github.com/fasterinnerlooper/mdterm/issues/88)) ([28ad04c](https://github.com/fasterinnerlooper/mdterm/commit/28ad04c552d3606d16c5c35f993dad3c5fc1afbf))
* **chocolatey:** address package validator suggestions ([#74](https://github.com/fasterinnerlooper/mdterm/issues/74)) ([aaeaa03](https://github.com/fasterinnerlooper/mdterm/commit/aaeaa032ea584353019abc61120b6c7272ab5e75))
* **fonts:** replace unlicensed small font and ship third-party notices ([#80](https://github.com/fasterinnerlooper/mdterm/issues/80)) ([070755a](https://github.com/fasterinnerlooper/mdterm/commit/070755a1da4d1b567eec5e6ab3bac385ab0e9c8b))
* harden pager lookup and sanitise terminal control characters ([#79](https://github.com/fasterinnerlooper/mdterm/issues/79)) ([f830565](https://github.com/fasterinnerlooper/mdterm/commit/f830565bb5ff140cf4c87fae1f67ec60ba4bce1a))
* make the pager work on Windows ([#78](https://github.com/fasterinnerlooper/mdterm/issues/78)) ([15f2864](https://github.com/fasterinnerlooper/mdterm/commit/15f28647955602586363e48a8fd4267ccc2ea4af))
* **release:** publish Scoop via deploy key and fix manifest download URL ([#71](https://github.com/fasterinnerlooper/mdterm/issues/71)) ([70080b8](https://github.com/fasterinnerlooper/mdterm/commit/70080b883dae59fd5885c5df9dd9f94ac82d72f6))
* render images wrapped in links via chafa ([#86](https://github.com/fasterinnerlooper/mdterm/issues/86)) ([e5623eb](https://github.com/fasterinnerlooper/mdterm/commit/e5623eb3dd5591bfb3a4c30777d351b70a639849))

## [1.3.7](https://github.com/fasterinnerlooper/mdterm/compare/v1.3.6...v1.3.7) (2026-12-01)


### Bug Fixes

* **release:** cut releases via release-please and repair package publishing ([8f0ac97](https://github.com/fasterinnerlooper/mdterm/commit/8f0ac97cc0483e3d2693cb1dc8c0df811e2d6ec0))
* **release:** cut releases via release-please and repair package publishing ([17a6c6e](https://github.com/fasterinnerlooper/mdterm/commit/17a6c6e15de8a90499d68ced17499d5726d50b31))
* render nested lists, header-less tables and inline elements correctly ([#68](https://github.com/fasterinnerlooper/mdterm/issues/68)) ([d1b8d1a](https://github.com/fasterinnerlooper/mdterm/commit/d1b8d1a462633b5f8e820ed476b78083f4971e85))
* rendering gaps, CLI exit codes and pager handling ([#72](https://github.com/fasterinnerlooper/mdterm/issues/72)) ([2eba3bf](https://github.com/fasterinnerlooper/mdterm/commit/2eba3bf87b8eda81a960e6b309e422213c8da308))
* ship the binary as mdterm on every platform ([#69](https://github.com/fasterinnerlooper/mdterm/issues/69)) ([124b045](https://github.com/fasterinnerlooper/mdterm/commit/124b045fb2616f471e138e8b081da68826d3b3c6))
