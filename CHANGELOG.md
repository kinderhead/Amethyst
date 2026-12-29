# Changes

* Added a language server.
* Changed some symbol boundaries to more accurately reflect the grammar.
* Allow compilation to continue past syntax errors. This may cause instability.

# Bug Fixes

* Fixed issue where some functions conditionally-compiled out would still be exported as a random junk UUID function.
* Fixed an issue with converting entity references to target selectors.
