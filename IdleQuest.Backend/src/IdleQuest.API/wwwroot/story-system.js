(function () {
    "use strict";

    const data = window.IdleQuestStoryData;
    let state = null;
    let currentChapter = null;
    let typeTimer = null;
    let pageTimer = null;
    let dialogueResolve = null;
    const storySkipKey = "idlequest-story-skip";

    function storySkipped() {
        try { return window.localStorage.getItem(storySkipKey) === "true"; }
        catch (_) { return false; }
    }

    function setStorySkipped(enabled) {
        try {
            if (enabled) window.localStorage.setItem(storySkipKey, "true");
            else window.localStorage.removeItem(storySkipKey);
        } catch (_) { }
    }

    class NarratorAudioService {
        constructor() {
            this.volume = 0.9;
            this.voice = null;
            this.synthesis = window.speechSynthesis;
            this.requestId = 0;
        }

        get available() {
            return Boolean(this.synthesis && "SpeechSynthesisUtterance" in window);
        }

        async ensureVoice() {
            if (!this.available) return null;
            let voices = this.synthesis.getVoices();
            if (voices.length === 0) {
                voices = await new Promise(resolve => {
                    let settled = false;
                    let timeout = null;
                    const handleVoices = () => {
                        if (settled) return;
                        settled = true;
                        if (timeout !== null) window.clearTimeout(timeout);
                        this.synthesis.removeEventListener("voiceschanged", handleVoices);
                        resolve(this.synthesis.getVoices());
                    };
                    timeout = window.setTimeout(handleVoices, 1200);
                    this.synthesis.addEventListener("voiceschanged", handleVoices);
                });
            }
            return voices.find(voice =>
                /^en-(GB|US)/i.test(voice.lang) &&
                /(male|daniel|david|george|ryan|sonia)/i.test(voice.name)
            ) || voices.find(voice => /^en-GB/i.test(voice.lang))
                || voices.find(voice => /^en/i.test(voice.lang))
                || voices[0]
                || null;
        }

        async speak(text) {
            if (!this.available || !text) return;
            this.stop();
            const requestId = this.requestId;
            const utterance = new SpeechSynthesisUtterance(text);
            this.voice = this.voice || await this.ensureVoice();
            if (requestId !== this.requestId) return;
            utterance.voice = this.voice;
            utterance.rate = 0.82;
            utterance.pitch = 0.78;
            utterance.volume = this.volume;
            this.synthesis.speak(utterance);
        }

        stop() {
            this.requestId++;
            if (this.available) this.synthesis.cancel();
        }
    }

    const narrator = new NarratorAudioService();

    function escapeHtml(value) {
        return String(value ?? "")
            .replaceAll("&", "&amp;")
            .replaceAll("<", "&lt;")
            .replaceAll(">", "&gt;")
            .replaceAll('"', "&quot;")
            .replaceAll("'", "&#039;");
    }

    function modal() {
        return document.getElementById("story-modal");
    }

    function modalContent() {
        return document.getElementById("story-modal-content");
    }

    function clearStoryTimers() {
        clearTimeout(typeTimer);
        clearTimeout(pageTimer);
        typeTimer = null;
        pageTimer = null;
    }

    function storyDuration(text, minimum) {
        const words = String(text || "").trim().split(/\s+/).filter(Boolean).length;
        return Math.max(minimum, words * 450 + 1800);
    }

    function syncStoryProgress(duration) {
        modalContent().querySelectorAll(".story-progress-fill").forEach(fill => {
            fill.style.animationDuration = `${duration}ms`;
        });
    }

    function close() {
        clearStoryTimers();
        narrator.stop();
        modal().classList.add("hidden");
        modalContent().innerHTML = "";
        if (dialogueResolve) {
            dialogueResolve(false);
            dialogueResolve = null;
        }
    }

    function artworkFor(chapter, kind) {
        const suffix = kind === "companion" ? "companion" : kind === "boss" ? "boss" : "chapter";
        const artworkId = kind === "companion" ? chapter.companionId : chapter.id;
        return `/story-art/${artworkId}-${suffix}.svg`;
    }

    function renderStorybook(chapter, pageIndex = 0) {
        clearStoryTimers();
        currentChapter = chapter;
        const pages = [
            {
                eyebrow: "CHAPTER " + chapter.number,
                title: chapter.title,
                subtitle: chapter.subtitle,
                text: chapter.introduction,
                kind: "chapter"
            },
            {
                eyebrow: chapter.bossName,
                title: "Guardian of " + chapter.location,
                subtitle: "The path ahead",
                text: chapter.bossIntro + " " + chapter.enemyLore,
                kind: "boss"
            },
            {
                eyebrow: "COMPANION",
                title: chapter.companionId.replaceAll("-", " ").replace(/\b\w/g, char => char.toUpperCase()),
                subtitle: "A soul found along the pilgrimage",
                text: chapter.companionBackstory,
                kind: "companion"
            }
        ];
        const page = pages[pageIndex];
        modal().classList.remove("hidden");
        modalContent().innerHTML = `
            <div class="story-transition min-h-screen flex items-center justify-center p-3 sm:p-6 bg-[radial-gradient(circle_at_top,#3a2818,#09070b_72%)]">
                <article class="story-page story-serif relative w-full max-w-3xl min-h-[70vh] rounded-sm p-8 sm:p-14">
                    <div class="relative z-10 flex flex-col min-h-[60vh]">
                        <div class="flex items-center justify-between gap-3 text-[11px] tracking-[0.28em] uppercase">
                            <span>${escapeHtml(page.eyebrow)}</span>
                            <button onclick="StorySystem.skipAllStory()" class="text-[9px] border border-amber-900/50 rounded-lg px-3 py-2 hover:bg-amber-900/20">SKIP STORY</button>
                        </div>
                        <div class="text-center my-6">
                            <img src="${artworkFor(chapter, page.kind)}"
                                alt="${escapeHtml(page.title)}"
                                class="story-artwork mx-auto w-full max-w-md h-56 sm:h-64 object-contain bg-zinc-950 rounded-lg border-4 border-amber-900/60 shadow-2xl">
                            <h2 class="text-3xl sm:text-5xl font-bold leading-tight mt-5">${escapeHtml(page.title)}</h2>
                            <p class="mt-3 text-sm italic opacity-70">${escapeHtml(page.subtitle)}</p>
                        </div>
                        <div class="text-lg sm:text-xl leading-relaxed flex-1">${escapeHtml(page.text)}</div>
                        <div class="mt-8 pt-5 border-t border-amber-900/40">
                            <div class="story-progress h-1 bg-amber-900/30 rounded overflow-hidden">
                                <div class="story-progress-fill h-full bg-amber-900"></div>
                            </div>
                        </div>
                    </div>
                </article>
            </div>
        `;
        narrator.speak(page.text);
        const duration = storyDuration(
            page.text,
            window.matchMedia("(prefers-reduced-motion: reduce)").matches ? 7000 : 8500);
        syncStoryProgress(duration);
        pageTimer = window.setTimeout(() => {
            if (pageIndex < pages.length - 1) renderStorybook(chapter, pageIndex + 1);
            else close();
        }, duration);
    }

    function typeText(text, element) {
        clearTimeout(typeTimer);
        element.textContent = "";
        element.classList.add("story-typewriter");
        if (window.matchMedia("(prefers-reduced-motion: reduce)").matches) {
            element.textContent = text;
            element.classList.remove("story-typewriter");
            return;
        }
        let index = 0;
        const step = () => {
            element.textContent = text.slice(0, index);
            index++;
            if (index <= text.length) typeTimer = setTimeout(step, 24);
            else element.classList.remove("story-typewriter");
        };
        step();
    }

    function showDialogue(chapter, ending = false) {
        clearStoryTimers();
        currentChapter = chapter;
        const text = ending ? chapter.ending : chapter.bossIntro;
        const title = ending ? "CHAPTER ENDING" : "BOSS ENCOUNTER";
        modal().classList.remove("hidden");
        modalContent().innerHTML = `
            <div class="story-dialogue story-transition min-h-screen flex items-end sm:items-center justify-center p-3 sm:p-6">
                <div class="w-full max-w-5xl">
                    <div class="grid lg:grid-cols-[minmax(0,1fr)_minmax(0,1.4fr)] gap-5 items-end">
                        <img src="${artworkFor(chapter, "boss")}"
                            alt="${escapeHtml(chapter.bossName)}"
                            class="story-artwork w-full h-72 sm:h-[430px] object-contain bg-zinc-950 rounded-2xl border-2 border-amber-500/70 shadow-2xl">
                        <div>
                            <div class="text-[10px] tracking-[0.3em] text-amber-400">${title}</div>
                            <h2 class="text-xl sm:text-3xl font-bold mt-2">${escapeHtml(ending ? data.narrator : chapter.bossName)}</h2>
                            <p class="text-[10px] text-zinc-400 mt-1">${ending ? "The pilgrimage continues" : chapter.location}</p>
                            <div class="bg-black/75 border border-amber-700 rounded-2xl p-5 sm:p-8 mt-4">
                                <div id="story-dialogue-text" class="story-serif text-lg sm:text-2xl leading-relaxed text-amber-100 min-h-[7rem]"></div>
                                <div class="story-progress h-1 bg-amber-900/30 rounded overflow-hidden mt-6">
                                    <div class="story-progress-fill h-full bg-amber-500"></div>
                                </div>
                                <div class="flex flex-wrap justify-end gap-2 mt-5">
                                    <button onclick="StorySystem.skipDialogue()" class="text-[9px] border border-zinc-600 px-3 py-2 rounded-lg hover:bg-zinc-800">SKIP DIALOGUE</button>
                                    <button onclick="StorySystem.skipAllStory()" class="text-[9px] border border-amber-700 px-3 py-2 rounded-lg hover:bg-amber-900">ALWAYS SKIP STORY</button>
                                </div>
                            </div>
                        </div>
                    </div>
                </div>
            </div>
        `;
        typeText(text, document.getElementById("story-dialogue-text"));
        narrator.speak(text);
        const duration = storyDuration(text, 9000);
        syncStoryProgress(duration);
        pageTimer = window.setTimeout(() => continueDialogue(), duration);
    }

    function continueDialogue() {
        clearStoryTimers();
        narrator.stop();
        modal().classList.add("hidden");
        modalContent().innerHTML = "";
        if (dialogueResolve) {
            dialogueResolve(true);
            dialogueResolve = null;
        }
    }

    async function loadState() {
        try {
            state = await apiFetch("/story");
            renderJournalPreview();
            return state;
        } catch (_) {
            showToast("Story journal is temporarily unavailable.", "amber");
            return null;
        }
    }

    function renderJournalPreview() {
        const container = document.getElementById("story-journal-preview");
        if (!container || !state) return;
        container.innerHTML = state.chapters.map(chapter => `
            <article class="bg-zinc-900 border ${chapter.unlocked ? "border-amber-700" : "border-zinc-800"} rounded-2xl p-5">
                <div class="flex items-start justify-between gap-4">
                    <div>
                        <div class="text-[9px] text-amber-400">CHAPTER ${chapter.number}</div>
                        <h3 class="text-sm font-bold mt-2">${chapter.unlocked ? escapeHtml(chapter.title) : "Locked Chapter"}</h3>
                        <p class="text-[9px] text-zinc-400 mt-2">${chapter.unlocked ? escapeHtml(chapter.subtitle) : `Unlocks at level ${chapter.requiredLevel}`}</p>
                    </div>
                    <img src="${chapter.unlocked ? artworkFor(chapter, "chapter") : "/story-art/locked.svg"}"
                        alt="" class="w-20 h-20 object-cover rounded-lg border border-amber-900">
                </div>
                ${chapter.unlocked
                    ? `<button onclick="StorySystem.openChapter('${chapter.id}')" class="mt-4 text-[9px] bg-amber-900 hover:bg-amber-700 px-3 py-2 rounded">${chapter.completed ? data.controls.replay : data.controls.continue}</button>`
                    : ""}
            </article>
        `).join("");
    }

    async function openChapter(chapterId) {
        if (!state) await loadState();
        if (!state) return;
        const chapter = state.chapters.find(item => item.id === chapterId);
        if (!chapter?.unlocked) {
            showToast("This chapter is still locked.", "amber");
            return;
        }
        await apiFetch(`/story/chapters/${chapterId}/open`, "POST");
        state = await apiFetch("/story");
        if (storySkipped()) return;
        renderStorybook(chapter);
    }

    async function showOpening() {
        if (!state) await loadState();
        if (!state || state.introSeen) return;
        if (storySkipped()) {
            await beginJourney(false);
            return;
        }
        modal().classList.remove("hidden");
        modalContent().innerHTML = `
            <div class="story-transition min-h-screen flex items-center justify-center p-3 sm:p-6 bg-[radial-gradient(circle_at_top,#4b3217,#09070b_72%)]">
                <article class="story-page story-serif relative w-full max-w-3xl rounded-sm p-8 sm:p-14">
                    <div class="relative z-10">
                        <div class="text-[10px] tracking-[0.28em] text-center uppercase">${data.narrator}</div>
                        <h1 class="text-3xl sm:text-5xl font-bold text-center mt-8">${data.openingTitle}</h1>
                        <p class="text-center italic opacity-70 mt-3">${data.openingSubtitle}</p>
                        <img src="/story-art/last-chronicler.svg"
                            alt="${data.narrator}"
                            class="story-artwork mx-auto w-full max-w-md h-64 object-contain bg-zinc-950 rounded-lg border-4 border-amber-900/60 shadow-2xl my-8">
                        <p class="text-lg sm:text-xl leading-relaxed">${data.openingText}</p>
                        <p class="text-xl sm:text-2xl font-bold text-center mt-8">${data.openingPrompt}</p>
                        <div class="story-progress h-1 bg-amber-900/30 rounded overflow-hidden mt-8">
                            <div class="story-progress-fill h-full bg-amber-900"></div>
                        </div>
                        <div class="flex justify-center gap-3 mt-6">
                            <button onclick="StorySystem.beginJourney()" class="text-[10px] bg-amber-900 hover:bg-amber-700 px-4 py-3 rounded-lg">CONTINUE</button>
                            <button onclick="StorySystem.skipOpening()" class="text-[10px] border border-amber-900 px-4 py-3 rounded-lg">SKIP STORY</button>
                        </div>
                    </div>
                </article>
            </div>
        `;
        const openingText = data.openingText + " " + data.openingPrompt;
        narrator.speak(openingText);
        const duration = storyDuration(openingText, 9000);
        syncStoryProgress(duration);
        pageTimer = window.setTimeout(beginJourney, duration);
    }

    async function beginJourney(openFirstChapter = true) {
        clearStoryTimers();
        try {
            const result = await apiFetch("/story/intro-seen", "POST");
            state = result.state;
        } catch (_) {
            state = state || null;
        }
        close();
        if (openFirstChapter && !storySkipped() && state?.chapters?.[0]?.unlocked)
            await openChapter(state.chapters[0].id);
    }

    async function skipOpening() {
        setStorySkipped(true);
        await beginJourney(false);
    }

    function skipDialogue() {
        continueDialogue();
    }

    function skipAllStory() {
        setStorySkipped(true);
        if (dialogueResolve) {
            continueDialogue();
            return;
        }
        close();
    }

    function toggleStorySkip() {
        setStorySkipped(!storySkipped());
        openJournal();
        showToast(storySkipped() ? "Story scenes will be skipped." : "Story scenes are enabled.", "amber");
    }

    async function showBossDialogue(dungeonId) {
        await loadState();
        if (!state) return true;
        const chapter = state.chapters.find(item => item.id === dungeonId);
        if (!chapter?.unlocked) {
            showToast("Reach the required level and defeat the previous boss to enter.", "amber");
            return false;
        }
        if (storySkipped()) return true;
        showDialogue(chapter, false);
        return new Promise(resolve => {
            dialogueResolve = resolve;
        });
    }

    async function showChapterEnding(dungeonId) {
        if (storySkipped()) return;
        if (!state) await loadState();
        if (!state) return;
        const chapter = state.chapters.find(item => item.id === dungeonId);
        if (!chapter) return;
        state = await apiFetch("/story");
        showDialogue(chapter, true);
    }

    function openJournal() {
        if (!state) {
            loadState().then(result => {
                if (result) openJournal();
            });
            return;
        }
        const chapters = state.chapters;
        modal().classList.remove("hidden");
        modalContent().innerHTML = `
            <div class="min-h-screen p-4 sm:p-8 bg-[radial-gradient(circle_at_top,#33210f,#09070b_72%)]">
                <div class="max-w-5xl mx-auto">
                    <div class="flex items-center justify-between mb-8">
                        <div>
                            <div class="text-[10px] tracking-[0.3em] text-amber-400">${data.narrator}</div>
                            <h1 class="text-2xl sm:text-4xl font-bold mt-2">${data.controls.journal}</h1>
                        </div>
                        <button onclick="StorySystem.close()" class="text-xs border border-zinc-600 px-4 py-2 rounded">${data.controls.close}</button>
                    </div>
                    <div class="mb-5 flex items-center justify-between gap-3 rounded-xl border border-amber-900/60 bg-zinc-950/70 p-4">
                        <div>
                            <div class="text-[10px] text-amber-300">STORY SCENES</div>
                            <div class="text-[9px] text-zinc-400 mt-1">Choose whether intros and boss dialogue play.</div>
                        </div>
                        <button onclick="StorySystem.toggleStorySkip()" class="text-[9px] rounded-lg px-3 py-2 ${storySkipped() ? "bg-emerald-900 text-emerald-200" : "border border-zinc-600 text-zinc-300"}">${storySkipped() ? "SKIP ON" : "SKIP OFF"}</button>
                    </div>
                    <div class="grid md:grid-cols-2 gap-4">
                        ${chapters.map(chapter => `
                            <article class="bg-zinc-900/90 border ${chapter.unlocked ? "border-amber-700" : "border-zinc-800"} rounded-2xl p-5">
                                <div class="flex justify-between gap-4">
                                    <div>
                                        <div class="text-[9px] text-amber-400">CHAPTER ${chapter.number}</div>
                                        <h2 class="text-lg font-bold mt-2">${chapter.unlocked ? escapeHtml(chapter.title) : "Locked Chapter"}</h2>
                                        <p class="text-[10px] text-zinc-400 mt-2">${chapter.unlocked ? escapeHtml(chapter.subtitle) : `Unlocks at level ${chapter.requiredLevel}`}</p>
                                    </div>
                                    <img src="${chapter.unlocked ? artworkFor(chapter, "chapter") : "/story-art/locked.svg"}"
                                        alt="" class="w-20 h-20 object-cover rounded-lg border border-amber-900">
                                </div>
                                ${chapter.unlocked ? `
                                    <div class="text-[9px] text-zinc-400 mt-4">${chapter.completed ? "COMPLETED" : chapter.opened ? "OPENED" : "NEW"}</div>
                                    <div class="mt-4 flex gap-2">
                                        <button onclick="StorySystem.openChapter('${chapter.id}')" class="text-[9px] bg-amber-900 hover:bg-amber-700 px-3 py-2 rounded">${chapter.completed ? data.controls.replay : data.controls.continue}</button>
                                        ${chapter.completed ? `<button onclick="StorySystem.showEnding('${chapter.id}')" class="text-[9px] border border-amber-800 px-3 py-2 rounded">ENDING</button>` : ""}
                                    </div>
                                ` : ""}
                            </article>
                        `).join("")}
                    </div>
                </div>
            </div>
        `;
    }

    async function showEnding(chapterId) {
        if (!state) await loadState();
        if (!state) return;
        const chapter = state.chapters.find(item => item.id === chapterId);
        if (!chapter?.completed) return;
        if (!storySkipped()) showDialogue(chapter, true);
    }

    window.StorySystem = Object.freeze({
        loadState,
        showOpening,
        beginJourney,
        skipOpening,
        skipDialogue,
        skipAllStory,
        toggleStorySkip,
        openChapter,
        openJournal,
        showBossDialogue,
        showChapterEnding,
        showEnding,
        close
    });
})();
