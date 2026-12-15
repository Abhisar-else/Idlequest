(function () {
    "use strict";

    const data = window.IdleQuestStoryData;
    let state = null;
    let currentChapter = null;
    let typeTimer = null;
    let dialogueResolve = null;
    let currentDialogueText = "";

    class NarratorAudioService {
        constructor() {
            this.muted = localStorage.getItem("iq_narrator_muted") === "true";
            this.voice = null;
            this.synthesis = window.speechSynthesis;
            this.onStatus = null;
        }

        get available() {
            return Boolean(this.synthesis && "SpeechSynthesisUtterance" in window);
        }

        selectVoice() {
            if (!this.available) return null;
            const voices = this.synthesis.getVoices();
            return voices.find(voice =>
                /en-(GB|US)/i.test(voice.lang) &&
                /(male|daniel|google uk english male|microsoft david)/i.test(voice.name)
            ) || voices.find(voice => /^en/i.test(voice.lang)) || voices[0] || null;
        }

        speak(text) {
            if (!this.available || this.muted || !text) return;
            this.stop();
            const utterance = new SpeechSynthesisUtterance(text);
            utterance.voice = this.voice || this.selectVoice();
            utterance.rate = 0.82;
            utterance.pitch = 0.78;
            utterance.volume = 0.9;
            utterance.onstart = () => this.report("Narrating");
            utterance.onend = () => this.report("Narration complete");
            utterance.onerror = () => this.report("Narration unavailable");
            this.synthesis.speak(utterance);
        }

        pause() {
            if (this.available && this.synthesis.speaking) this.synthesis.pause();
        }

        resume() {
            if (this.available && this.synthesis.paused) this.synthesis.resume();
        }

        stop() {
            if (this.available) this.synthesis.cancel();
            this.report("Narration stopped");
        }

        toggleMute() {
            this.muted = !this.muted;
            localStorage.setItem("iq_narrator_muted", String(this.muted));
            if (this.muted) this.stop();
            return this.muted;
        }

        report(status) {
            if (this.onStatus) this.onStatus(status);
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

    function close() {
        clearTimeout(typeTimer);
        narrator.stop();
        modal().classList.add("hidden");
        modalContent().innerHTML = "";
        if (dialogueResolve) {
            dialogueResolve(false);
            dialogueResolve = null;
        }
    }

    function narratorControls() {
        return `
            <div class="flex flex-wrap items-center gap-2 text-[9px]">
                <button onclick="StorySystem.narrate()" class="bg-amber-900/80 hover:bg-amber-700 px-3 py-2 rounded">${data.controls.play}</button>
                <button onclick="StorySystem.pauseNarration()" class="bg-zinc-800 hover:bg-zinc-700 px-3 py-2 rounded">PAUSE</button>
                <button onclick="StorySystem.resumeNarration()" class="bg-zinc-800 hover:bg-zinc-700 px-3 py-2 rounded">RESUME</button>
                <button data-narrator-mute onclick="StorySystem.toggleMute()" class="bg-zinc-800 hover:bg-zinc-700 px-3 py-2 rounded">${narrator.muted ? data.controls.unmute : data.controls.mute}</button>
                <button onclick="StorySystem.stopNarration()" class="bg-zinc-800 hover:bg-zinc-700 px-3 py-2 rounded">${data.controls.stop}</button>
                <span id="narrator-status" class="text-zinc-400">${narrator.available ? "Narrator ready" : "Narration unavailable"}</span>
            </div>
        `;
    }

    function renderStorybook(chapter, pageIndex = 0) {
        currentChapter = chapter;
        const pages = [
            {
                eyebrow: "CHAPTER " + chapter.number,
                title: chapter.title,
                subtitle: chapter.subtitle,
                text: chapter.introduction,
                location: chapter.location,
                emoji: chapter.emoji
            },
            {
                eyebrow: chapter.bossName,
                title: "Guardian of " + chapter.location,
                subtitle: "The path ahead",
                text: chapter.bossIntro + " " + chapter.enemyLore,
                location: chapter.location,
                emoji: chapter.emoji
            },
            {
                eyebrow: "COMPANION",
                title: chapter.companionId.replaceAll("-", " ").replace(/\b\w/g, char => char.toUpperCase()),
                subtitle: "A soul found along the pilgrimage",
                text: chapter.companionBackstory,
                location: chapter.location,
                emoji: "✦"
            }
        ];
        const page = pages[pageIndex];
        modal().classList.remove("hidden");
        modalContent().innerHTML = `
            <div class="min-h-screen flex items-center justify-center p-3 sm:p-6 bg-[radial-gradient(circle_at_top,#3a2818,#09070b_72%)]">
                <article class="story-page story-serif relative w-full max-w-3xl min-h-[70vh] rounded-sm p-8 sm:p-14">
                    <div class="relative z-10 flex flex-col min-h-[60vh]">
                        <div class="flex justify-between items-start gap-4">
                            <div class="text-[11px] tracking-[0.28em] uppercase">${escapeHtml(page.eyebrow)}</div>
                            <button onclick="StorySystem.close()" class="text-xs font-bold hover:text-red-900">${data.controls.close}</button>
                        </div>
                        <div class="text-center my-8">
                            <div class="text-6xl mb-5">${page.emoji}</div>
                            <h2 class="text-3xl sm:text-5xl font-bold leading-tight">${escapeHtml(page.title)}</h2>
                            <p class="mt-3 text-sm italic opacity-70">${escapeHtml(page.subtitle)}</p>
                        </div>
                        <div class="text-lg sm:text-xl leading-relaxed flex-1">${escapeHtml(page.text)}</div>
                        <div class="mt-8 pt-5 border-t border-amber-900/40">
                            ${narratorControls()}
                            <div class="flex justify-between gap-3 mt-5">
                                <button onclick="StorySystem.storybookPage(${Math.max(0, pageIndex - 1)})"
                                    class="px-4 py-2 border border-amber-900/60 rounded disabled:opacity-30"
                                    ${pageIndex === 0 ? "disabled" : ""}>${data.controls.previous}</button>
                                <button onclick="${pageIndex === pages.length - 1
                                    ? "StorySystem.close()"
                                    : `StorySystem.storybookPage(${pageIndex + 1})`}"
                                    class="px-5 py-2 bg-amber-900 text-amber-100 rounded">${pageIndex === pages.length - 1
                                        ? data.controls.continue
                                        : data.controls.next}</button>
                            </div>
                        </div>
                    </div>
                </article>
            </div>
        `;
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
        currentChapter = chapter;
        const text = ending ? chapter.ending : chapter.bossIntro;
        currentDialogueText = text;
        const title = ending ? "CHAPTER ENDING" : "BOSS ENCOUNTER";
        modal().classList.remove("hidden");
        modalContent().innerHTML = `
            <div class="story-dialogue min-h-screen flex items-end sm:items-center justify-center p-3 sm:p-6">
                <div class="w-full max-w-4xl">
                    <div class="flex items-center gap-4 sm:gap-6 mb-4">
                        <div class="w-24 h-24 sm:w-36 sm:h-36 rounded-full border-2 border-amber-400 bg-zinc-900 flex items-center justify-center text-5xl sm:text-7xl">${chapter.emoji}</div>
                        <div>
                            <div class="text-[10px] tracking-[0.3em] text-amber-400">${title}</div>
                            <h2 class="text-xl sm:text-3xl font-bold mt-2">${escapeHtml(ending ? data.narrator : chapter.bossName)}</h2>
                            <p class="text-[10px] text-zinc-400 mt-1">${ending ? "The pilgrimage continues" : chapter.location}</p>
                        </div>
                    </div>
                    <div class="bg-black/75 border border-amber-700 rounded-2xl p-5 sm:p-8">
                        <div id="story-dialogue-text" class="story-serif text-lg sm:text-2xl leading-relaxed text-amber-100 min-h-[6rem]"></div>
                        <div class="mt-6">${narratorControls()}</div>
                        <div class="flex justify-end gap-3 mt-6">
                            <button onclick="StorySystem.skipDialogue()" class="text-[10px] px-4 py-2 border border-zinc-600 rounded">${data.controls.skip}</button>
                            <button onclick="StorySystem.continueDialogue()" class="text-[10px] px-5 py-2 bg-amber-700 hover:bg-amber-600 rounded">${data.controls.continue}</button>
                        </div>
                    </div>
                </div>
            </div>
        `;
        typeText(text, document.getElementById("story-dialogue-text"));
        narrator.speak(text);
    }

    function continueDialogue() {
        clearTimeout(typeTimer);
        narrator.stop();
        modal().classList.add("hidden");
        modalContent().innerHTML = "";
        if (dialogueResolve) {
            dialogueResolve(true);
            dialogueResolve = null;
        }
    }

    function skipDialogue() {
        const element = document.getElementById("story-dialogue-text");
        if (element && element.textContent.length < currentDialogueText.length) {
            clearTimeout(typeTimer);
            element.textContent = currentDialogueText;
            element.classList.remove("story-typewriter");
            return;
        }
        continueDialogue();
    }

    async function loadState() {
        try {
            state = await apiFetch("/story");
            renderJournalPreview();
            return state;
        } catch (error) {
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
                    <div class="text-4xl">${chapter.unlocked ? chapter.emoji : "🔒"}</div>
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
        renderStorybook(chapter);
    }

    async function showOpening() {
        if (!state) await loadState();
        if (!state) return;
        if (state.introSeen) return;
        const chapter = state.chapters.find(item => item.id === "forest-guardian");
        modal().classList.remove("hidden");
        modalContent().innerHTML = `
            <div class="min-h-screen flex items-center justify-center p-3 sm:p-6 bg-[radial-gradient(circle_at_top,#4b3217,#09070b_72%)]">
                <article class="story-page story-serif relative w-full max-w-3xl rounded-sm p-8 sm:p-14">
                    <div class="relative z-10">
                        <div class="text-[10px] tracking-[0.28em] text-center uppercase">${data.narrator}</div>
                        <h1 class="text-3xl sm:text-5xl font-bold text-center mt-8">${data.openingTitle}</h1>
                        <p class="text-center italic opacity-70 mt-3">${data.openingSubtitle}</p>
                        <div class="text-7xl text-center my-10">📖</div>
                        <p class="text-lg sm:text-xl leading-relaxed">${data.openingText}</p>
                        <p class="text-xl sm:text-2xl font-bold text-center mt-8">${data.openingPrompt}</p>
                        <div class="mt-8">${narratorControls()}</div>
                        <button onclick="StorySystem.beginJourney()" class="w-full mt-6 bg-amber-900 hover:bg-amber-700 text-amber-100 py-3 rounded">${data.controls.continue}</button>
                    </div>
                </article>
            </div>
        `;
        narrator.speak(data.openingText + " " + data.openingPrompt);
    }

    async function beginJourney() {
        const result = await apiFetch("/story/intro-seen", "POST");
        state = result.state;
        close();
        if (state?.chapters?.[0]?.unlocked)
            await openChapter(state.chapters[0].id);
    }

    async function showBossDialogue(dungeonId) {
        if (!state) await loadState();
        if (!state) return true;
        const chapter = state.chapters.find(item => item.id === dungeonId);
        if (!chapter?.unlocked) return true;
        showDialogue(chapter, false);
        return new Promise(resolve => {
            dialogueResolve = resolve;
        });
    }

    async function showChapterEnding(dungeonId) {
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
                    <div class="grid md:grid-cols-2 gap-4">
                        ${chapters.map(chapter => `
                            <article class="bg-zinc-900/90 border ${chapter.unlocked ? "border-amber-700" : "border-zinc-800"} rounded-2xl p-5">
                                <div class="flex justify-between gap-4">
                                    <div>
                                        <div class="text-[9px] text-amber-400">CHAPTER ${chapter.number}</div>
                                        <h2 class="text-lg font-bold mt-2">${chapter.unlocked ? escapeHtml(chapter.title) : "Locked Chapter"}</h2>
                                        <p class="text-[10px] text-zinc-400 mt-2">${chapter.unlocked ? escapeHtml(chapter.subtitle) : `Unlocks at level ${chapter.requiredLevel}`}</p>
                                    </div>
                                    <div class="text-4xl">${chapter.unlocked ? chapter.emoji : "🔒"}</div>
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
        showDialogue(chapter, true);
    }

    function storybookPage(pageIndex) {
        if (!currentChapter) return;
        renderStorybook(currentChapter, pageIndex);
    }

    function narrate() {
        narrator.speak(currentDialogueText || currentChapter?.introduction || "");
    }

    function toggleMute() {
        narrator.toggleMute();
        document.querySelectorAll("[data-narrator-mute]").forEach(button => {
            button.textContent = narrator.muted ? data.controls.unmute : data.controls.mute;
        });
        if (document.getElementById("narrator-status"))
            document.getElementById("narrator-status").textContent =
                narrator.muted ? "Narration muted" : "Narration ready";
    }

    narrator.onStatus = status => {
        const element = document.getElementById("narrator-status");
        if (element) element.textContent = status;
    };

    window.StorySystem = Object.freeze({
        loadState,
        showOpening,
        beginJourney,
        openChapter,
        openJournal,
        showBossDialogue,
        showChapterEnding,
        showEnding,
        storybookPage,
        continueDialogue,
        skipDialogue,
        narrate,
        toggleMute,
        pauseNarration: () => narrator.pause(),
        resumeNarration: () => narrator.resume(),
        stopNarration: () => narrator.stop(),
        close
    });
})();
