# Changes

* Added a language server.
* Changed some symbol boundaries to more accurately reflect the grammar.
* Allow compilation to continue past syntax errors. This may cause instability.
* Temporarily removed Mac support due to Github Actions reliability.

# Bug Fixes

* Fixed issue where some functions conditionally-compiled out would still be exported as a random junk UUID function.
* Fixed an issue with converting entity references to target selectors.
* Fixed some typos.
* Fixed an issue where calling functions with an implicit `this` in the same scope would fail.
