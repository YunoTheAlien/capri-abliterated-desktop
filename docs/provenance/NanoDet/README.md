# NanoDet export provenance

Her eyes' detector (lib/nanodet/nanodet-plus-m-1.5x_416-op9.onnx) is NanoDet-Plus-m-1.5x 416 by RangiLyu
(Apache-2.0), exported again at ONNX opset 9, IR 4, for the Windows ML built into Windows 10 (opsets 7 to 9, IR up to
4: https://learn.microsoft.com/en-us/windows/ai/windows-ml/onnx-versions).

1. Source: https://github.com/RangiLyu/nanodet at be9b4a9001d7f9b6fc89c2df31ae8d428e35b4f0, its LICENSE read at that
   commit.
2. Weights: nanodet-plus-m-1.5x_416_checkpoint.ckpt from the GitHub release v1.0.0-alpha-1, sha256
   98ee1275414c4628db0a0b1905c18a7f28c778cbf16e966ee4a4d68bffd9eef7. The backbone file torch fetches while building
   the model (ShuffleNetV2 1.5x) is overwritten by the checkpoint's weights.
3. Tools: Python 3.13 in a virtual environment; torch 2.15.0+cpu from download.pytorch.org; onnx 1.23.2, onnxruntime
   1.32.0, numpy, opencv and pytorch-lightning from PyPI.
4. Export: export9.py.txt (kept here as it was run), `torch.onnx.export(..., opset_version=9, dynamo=False)`, then
   ir_version set to 4 and onnx.checker run. Opsets 8 and 7 cannot export: torch has no upsample_bilinear2d below 9.
   The onnx version converter cannot take the released opset 11 file down either (no Slice adapter below 11).
5. Result: sha256 daa8f7f00771a1883a38273d772a907a94ba601c5f5464adc60b7c1ebb69c33a, 9,926,844 bytes.
6. Checked on one real frame against the released opset 11 file in ONNX Runtime on the processor:
   1. Windows ML on the card: largest output difference 1.9e-5; the same 6 boxes, IoU 1.000.
   2. ONNX Runtime or Windows ML on the processor: largest score difference 0.12, the same 6 boxes, IoU 0.962 to
      0.986. Upsample-9 on the processor samples differently from Resize-11; the card's matches.
