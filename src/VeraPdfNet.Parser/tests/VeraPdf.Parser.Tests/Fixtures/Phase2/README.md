# Phase 2 parser reference fixtures

These small PDFs were authored from scratch for the native parser tests.
qpdf 12.4.2 (`qpdf-12.4.2-mingw64`) independently checked the fixtures; the
executable was used only during fixture creation and is not a build or test
dependency.

| Fixture | qpdf reference result | SHA-256 |
|---|---|---|
| `traditional-xref.pdf` | `--check` succeeds; PDF 1.4; object 4 is an uncompressed stream | `F2B5B3B1D0D6C1221D7D4D0A4CB9D2C07BBDDBE2595C3C1BAD27EF45F4698887` |
| `xref-object-streams.pdf` | `--check` succeeds; PDF 1.5; objects 2–4 are compressed in object stream 1; object 6 is an xref stream | `BE7ED3F13B414D1B3E41D08523A607DAEE337543EADFE16E20100FDCDC209E00` |
| `incremental-revision.pdf` | `--check` succeeds; newest xref resolves object 4 to the appended stream | `1178591E0464E9B05A9E532A8CC1582C5426586FA72D8FB2CD739E5FDEA3C32E` |
| `aes256-r5.pdf` | `--check` succeeds; R=5 and AESV3 for strings and streams; both user and owner passwords accepted | `F36AF329A5FB93BFF99C29B5AE75FE64355132BDD631E86A50EAE0F0F0F1A4BB` |
| `aes256-r6.pdf` | `--check` succeeds; R=6 and AESV3 for strings and streams; both user and owner passwords accepted | `59A25797BFBD7FB27C1DC90AB1BFB21DFC9ADD2B97833B8E51DA512A526A7011` |
| `malformed-startxref.pdf` | `--check` exits 3 with an invalid-offset warning and reconstructs the xref table; the native reader rejects the invalid offset | `E4E6800411C20D86AFE387AE0D7660A95472B41B0D9BF8AE3E88A688C0D3CAD3` |
| `malformed-object-header.pdf` | `--check` exits 3; qpdf cannot find object 4 after xref reconstruction, and the native resolver rejects its mismatched object header | `B7AE521D0510E45DA32C83E8DFE7F798E5456AA30B97B48EAF9BF21ABF05ECD6` |

`xref-object-streams.pdf` was produced with
`--stream-data=preserve --object-streams=generate --force-version=1.5`.
`aes256-r5.pdf` and `aes256-r6.pdf` were produced with
`--stream-data=preserve --encrypt secret owner-secret 256`, adding
`--force-R5` for the R5 fixture. The incremental fixture appends a valid
object-4 update and `/Prev` trailer to the traditional fixture.
`malformed-startxref.pdf` changes only the final `startxref` offset;
`malformed-object-header.pdf` changes object 4's header while retaining its
xref entry. qpdf's recovery behavior for malformed files is recorded as a
deliberate difference; the native parser rejects invalid offsets and mismatched
object headers explicitly rather than reconstructing missing xref evidence.
