# CrawlAway (Boss Baby Edition)

A VR horror crawl-escape game built in Unity for **COMP 590: Virtual Reality and Game Development** (UNC Chapel Hill, Fall 2026).

You play as a baby crawling through a house at floor level, trying to escape. Reach your parents' room for the good ending. Fail, and you get the bad ending.

## Team

- Zhi
- Nithya
- Michelle
- Hye-Rynn Jeong

## Requirements

- **Unity 6000.5.9f1**. Use this exact version so scene and package files stay compatible.
- **Meta XR SDK** (Building Blocks)
- A Meta Quest headset, connected via Link or built to the device

## Getting Started

```bash
git clone https://github.com/zyang310/CrawlAway.git
cd CrawlAway
```

1. Open the project folder in Unity Hub with version 6000.5.9f1.
2. Let Unity import packages. The first import can take a while.
3. Open the **House** scene.
4. Connect your headset and press Play, or build to the device.

## Project Structure

- **House scene**: the main level. Each teammate decorates and builds rooms here.
- **Start room**: contains the crib nursery where the player begins.
- **Parents' room**: the goal room that triggers the good ending.
- **Upstairs common area**: connects the upstairs rooms.

## Gameplay

- **Viewpoint**: the camera sits at floor height, so the player crawls like a baby.
- **Good ending**: reach the parents' room.
- **Bad ending**: <!-- TODO: describe the trigger (Michelle) -->
- **Controls / locomotion**: <!-- TODO: list controller inputs -->

## Collaboration Workflow

Each person works on their own branch and merges into `main` when their part is stable.

```bash
git fetch --all --prune
git checkout <your-branch>
git pull
git merge main        # bring in teammates' latest work
```

Tips for working in Unity with Git:

- **Close Unity before pulling or merging.** Open scenes can overwrite incoming changes.
- **Avoid editing the same scene at the same time.** Unity scene merges conflict easily, so coordinate before touching the House scene.
- **Commit `.meta` files** together with the assets they belong to.

## Credits

- Built with the Meta XR SDK
- Third-party assets: <!-- TODO: list free assets and their sources -->
