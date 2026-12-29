# Tests

Runs the tests of `Client` in batch mode, without the Test Runner window.

```sh
Tools/Tests/run-tests.sh                                   # EditMode, then PlayMode
Tools/Tests/run-tests.sh PlayMode                          # only these
FILTER=ScreenStackManager Tools/Tests/run-tests.sh         # only tests whose full name contains this regular expression
```

It runs on macOS and in Git Bash on Windows. Unity must be installed and activated, and `Client` must not be open in the editor.
Some tests open an editor window for a moment, and some look at what a camera has rendered, so a graphics device is needed.

| Variable | Meaning | Default |
|---|---|---|
| `UNITY` | Unity executable | The version used by `Client`, installed with Unity Hub |
| `OUT_DIR` | Folder for the results (`EditMode.xml`, `PlayMode.xml`) and logs | A new temporary folder |
| `FILTER` | Only tests whose full name contains this regular expression | All tests |

The exit code is 0 when all tests passed.
