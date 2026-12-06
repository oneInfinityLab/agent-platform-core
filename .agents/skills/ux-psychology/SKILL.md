---
name: ux-psychology
description: Ethical UX psychology design and audit workflow based on 6 core principles (Smart Defaults, Goal Gradient, Reciprocity, IKEA Effect, Loss Aversion, Anchoring & Contrast). Load on-demand whenever designing, auditing, or refactoring any UI/UX flow.
---

# UX Psychology Workflow

Apply these **6 UX psychology principles** (adapted from *"The UX Psychology Behind Apps People Can't Stop Using"*, UX Peak) whenever designing, auditing, or refactoring user interfaces, onboarding flows, forms, dashboards, or chat workspaces.

> **Ethical Guardrail:** Use every principle strictly to reduce friction, clarify choices, prevent accidental data loss, and build trust. Never implement dark patterns, fake urgency, fake scarcity, or deceptive traps.

---

## The 6 Core Principles

### 1. Smart Defaults (Reduce Decision Fatigue)
- **Rule:** Never make users start from a blank slate when a sensible default exists. Shift the task from *"creating from scratch"* to *"scanning and adjusting."*
- **Apply:** Pre-select the most common safe option (e.g., `Priority = Medium`, read-only `Status`, upcoming date), pre-fill known identity/context fields, and offer one-click starter chips or context handoff (e.g., *"Use last chat message"*).

### 2. The Goal Gradient Effect (Never Start at 0%)
- **Rule:** Momentum drives completion—users accelerate as they see proximity to a finish line.
- **Apply:** Onboarding/readiness bars should credit automatic steps first (e.g., starting at 40–50%: *"Identity verified ✓, Workspace active ✓"*). Show live form completion pills (`2 / 3 ready`) and explicit multi-stage status progress.

### 3. Reciprocity (Deliver Value Before Friction)
- **Rule:** Give tangible utility immediately before asking for heavy configuration, forms, or sign-up effort.
- **Apply:** Provide interactive quick actions, live previews, or instant search results on click #1 so the user experiences real value before filling out detailed forms.

### 4. The IKEA Effect (Investment & Ownership)
- **Rule:** Users value and adopt workspaces they can lightly customize to fit their own workflow.
- **Apply:** Support low-friction personalization persisted per user (e.g., pinning favorite workflows, remembering collapsed/active panel tabs, greeting by real authenticated identity).

### 5. Loss Aversion (Frame Risk & Prevent Data Loss)
- **Rule:** Preventing loss is a stronger signal than passive gain messaging.
- **Apply:** Guard unsaved form drafts with a clear confirmation banner (*"Discard unsaved changes or keep editing?"*) instead of silently wiping inputs. Surface SLA risks, destructive actions, and inline validation errors clearly (never jarring `alert()` popups).

### 6. Anchoring & Contrast (Control Visual Hierarchy)
- **Rule:** The first thing a user sees sets the visual anchor by which they judge everything else.
- **Apply:** Keep one unmistakable primary workspace anchor; consolidate competing sidebar/dashboard cards into 2–3 focused tabs; distinguish primary vs. secondary actions with clear visual contrast; replace raw GUIDs and blank boxes with short copyable IDs and helpful empty states.

---

## Pre-Ship UI/UX Checklist
Before marking any UI task complete, verify:
- [ ] **Smart Defaults:** Forms pre-fill safe defaults and known user context; empty states offer next actions.
- [ ] **Goal Gradient:** Progress/readiness indicators start above 0% when prerequisites are met; submit buttons show loading states.
- [ ] **Reciprocity:** First-click utility works without requiring users to guess syntax or complete setup walls.
- [ ] **IKEA Effect:** User preferences (pinned items, tabs, layout state) persist cleanly.
- [ ] **Loss Aversion:** Switching away from dirty forms warns before discarding; destructive actions are clearly labeled; no `alert()`.
- [ ] **Anchoring & Hygiene:** Clean responsive layout (desktop `1280px` + tablet `768px` + mobile), visible `<label>` elements, `aria-live` regions, zero `innerHTML` XSS sinks, and zero console/404 errors.
