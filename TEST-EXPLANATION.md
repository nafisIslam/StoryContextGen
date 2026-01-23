# Test Case Explanation

## Input: test-story.json

The configuration specifies these folders should be **visible**:
- `Functions/woms-proposal` (and all its contents)
- `MatrixWeb/src/Matrix.API.ComponentTests`
- `MatrixWeb/src/Matrix.API`
- `MatrixWeb/src/Matrix.Web`
- `MatrixWeb/src/Matrix.Domain`

## Expected Behavior

### What Should Be VISIBLE:
1. **Functions** (parent directory - needed to navigate)
2. **Functions/woms-proposal** (directly allowed)
3. **Functions/woms-proposal/** (all files and subdirectories under this)
4. **MatrixWeb** (parent directory - needed to navigate)
5. **MatrixWeb/src** (parent directory - needed to navigate)
6. **MatrixWeb/src/Matrix.API.ComponentTests** (directly allowed)
7. **MatrixWeb/src/Matrix.API** (directly allowed)
8. **MatrixWeb/src/Matrix.Web** (directly allowed)
9. **MatrixWeb/src/Matrix.Domain** (directly allowed)
10. **All subdirectories and files** under each of the allowed folders above

### What Should Be HIDDEN (in files.exclude):
1. **Functions/crm-reporting** (not in allowlist)
2. **Functions/other-folder** (any other Functions subdirectories not in allowlist)
3. **MatrixWeb/src/Matrix.Other** (any other MatrixWeb/src subdirectories not in allowlist)
4. **Top-level directories** not needed: Apps, QaDb, Services, WebAutomation, etc.
5. **Common build artifacts**: **/bin, **/obj, **/.vs, **/node_modules
6. **.git** folder

## Expected Output: expected-settings.json

This file shows what the `files.exclude` section should contain. Note that:
- Only directories that actually exist will appear in the exclude list
- The list should include subdirectories at all levels, not just top-level
- Parent directories needed for navigation are NOT excluded

## Key Test Points

1. ✅ Subdirectories under Functions (like crm-reporting) should be excluded
2. ✅ Subdirectories under MatrixWeb/src (other than the 4 allowed ones) should be excluded
3. ✅ Top-level directories not needed should be excluded
4. ✅ All files and folders under allowed paths should be visible (not excluded)


