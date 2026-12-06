# 12 · Where do we cut?

## The idea

Before an app is split into services, it needs boundaries. A boundary says which code owns which data, and what
everyone else may ask it for. Draw the boundaries inside the one app first (a modular monolith), along the lines where
the business uses different words. Then pull a module out as a service only when it needs something a module can't
have: its own scaling, its own failure or security isolation, or its own deploy rhythm.

## The story

Ladle & Loom is about to open a European warehouse, so stock has to be counted per region. The change to the stock
table goes out on a Wednesday afternoon, and the cart starts showing "sold out" for half the shop. Three pieces of code
had been updated. Ten read the stock table.

The first idea is one service per table. The demo shows why that's worse, and what works.

## What it builds

A small model of the storefront: 14 pieces of code and the tables each one reads. It asks the same four questions of
four designs, then runs the boundary check that a build would run.

| Design | What it is |
|---|---|
| 1 | Today: one app, every piece of code reads any table |
| 2 | One service per table |
| 3 | A modular monolith: one app, modules that own their tables |
| 4 | The modular monolith with stock and payments pulled out as services |

## Run it

```bash
python3 boundaries.py
dotnet run Boundaries.cs
```

Both print the same output.

## What it prints

```
1. today: one app, every piece of code reads any table
  pieces to edit for the change           10   of 14, in 6 folders
  deploys that must go out together        1   the whole app
  network calls in one checkout            0
  checkouts that fail per 10,000          10

2. the weekend prototype: one service per table
  pieces to edit for the change           10   the same pieces, now over HTTP
  deploys that must go out together        2   the stock service and the storefront
  network calls in one checkout            7
  checkouts that fail per 10,000          80
```

(Trimmed. Designs 3 and 4 and the boundary check follow.)

Splitting by table leaves the number of edits at 10 and takes checkout from 10 failures in 10,000 to 80. The modular
monolith brings the edits down to 3 with no network calls at all. Pulling out stock and payments keeps the 3 edits and
costs two network calls in checkout.

## How the numbers are worked out

- **Pieces to edit:** every piece of code that reads the stock table directly. Behind an interface, only the stock
  module's own pieces do.
- **Checkouts that fail:** every service is assumed to be up 99.9% of the time, and a checkout needs the storefront
  plus every service it calls over the network.
- **The boundary check:** every table has one owning module. A read by any other module is a crossing, and a crossing
  fails the build.

## Try it

Add `"accounts"` and `"catalogue"` to `EXTRACTED` and look at design 4 again. Then change `admin.adjust_stock`'s module
from `"stock"` to `"admin"` and read the boundary check's output.
