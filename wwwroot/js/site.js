(() => {
    const documentRoot = document.documentElement;
    const body = document.body;
    const themeSelector = document.getElementById("themeSelector");
    const defaultTheme = "saas";
    const prefersReducedMotion = window.matchMedia("(prefers-reduced-motion: reduce)");
    const applyTheme = (theme) => {
        const nextTheme = theme || defaultTheme;
        documentRoot.setAttribute("data-theme", nextTheme);
        if (themeSelector) {
            themeSelector.value = nextTheme;
        }
    };

    try {
        const storedTheme = window.localStorage.getItem("studyforge-theme");
        applyTheme(storedTheme || defaultTheme);
    } catch {
        applyTheme(defaultTheme);
    }

    if (themeSelector) {
        themeSelector.addEventListener("change", () => {
            applyTheme(themeSelector.value);
            try {
                window.localStorage.setItem("studyforge-theme", themeSelector.value);
            } catch {
                // Ignore storage failures and keep the active session theme.
            }
        });
    }

    const revealTargets = document.querySelectorAll(".sf-hero, .sf-page-head, .sf-panel, .sf-stat-card, .sf-question-card, .sf-meta-strip, .sf-overview-card, .sf-project-feature, .sf-project-info-item, .sf-activity-item, .sf-workflow-step, .sf-mini-metric, .sf-upload-dropzone, .sf-auth-copy, .sf-auth-card, .sf-project-hero-copy, .sf-project-hero-card, .sf-about-depth, .sf-about-column, .sf-about-signature");
    revealTargets.forEach((element, index) => {
        element.classList.add("sf-reveal");
        element.style.setProperty("--sf-reveal-delay", `${Math.min(index * 70, 420)}ms`);
    });

    if ("IntersectionObserver" in window) {
        const revealObserver = new IntersectionObserver((entries, observer) => {
            entries.forEach((entry) => {
                if (!entry.isIntersecting) {
                    return;
                }

                entry.target.classList.add("is-visible");
                observer.unobserve(entry.target);
            });
        }, {
            threshold: 0.18,
            rootMargin: "0px 0px -40px 0px"
        });

        revealTargets.forEach((element) => revealObserver.observe(element));
    } else {
        revealTargets.forEach((element) => element.classList.add("is-visible"));
    }

    const updateScrollState = () => {
        body.classList.toggle("is-scrolled", window.scrollY > 18);
    };

    updateScrollState();
    window.addEventListener("scroll", updateScrollState, { passive: true });

    if (!prefersReducedMotion.matches) {
        const orbOne = document.querySelector(".sf-ambient-orb-one");
        const orbTwo = document.querySelector(".sf-ambient-orb-two");
        let pointerFrame = null;
        let pointerX = 0;
        let pointerY = 0;

        const applyAmbientParallax = () => {
            pointerFrame = null;

            const moveX = (pointerX - window.innerWidth / 2) / window.innerWidth;
            const moveY = (pointerY - window.innerHeight / 2) / window.innerHeight;

            if (orbOne) {
                orbOne.style.transform = `translate3d(${moveX * -22}px, ${moveY * -16}px, 0)`;
            }

            if (orbTwo) {
                orbTwo.style.transform = `translate3d(${moveX * 18}px, ${moveY * 20}px, 0)`;
            }
        };

        window.addEventListener("pointermove", (event) => {
            pointerX = event.clientX;
            pointerY = event.clientY;

            if (pointerFrame !== null) {
                return;
            }

            pointerFrame = window.requestAnimationFrame(applyAmbientParallax);
        }, { passive: true });
    }

    const aboutStage = document.querySelector("[data-about-stage='true']");
    if (aboutStage && !prefersReducedMotion.matches) {
        const layers = aboutStage.querySelectorAll("[data-about-layer]");
        let aboutFrame = null;
        let aboutPointerX = window.innerWidth / 2;
        let aboutPointerY = window.innerHeight / 2;

        const paintAboutStage = () => {
            aboutFrame = null;

            const bounds = aboutStage.getBoundingClientRect();
            const relativeX = ((aboutPointerX - bounds.left) / bounds.width) - 0.5;
            const relativeY = ((aboutPointerY - bounds.top) / bounds.height) - 0.5;
            const scrollFactor = Math.min(Math.max((window.scrollY - aboutStage.offsetTop + 180) / 900, -0.2), 0.9);

            layers.forEach((layer) => {
                const depth = Number(layer.getAttribute("data-about-layer") || "1");
                const translateX = relativeX * 22 * depth;
                const translateY = (relativeY * 18 * depth) + (scrollFactor * -18 * depth);
                layer.style.transform = `translate3d(${translateX}px, ${translateY}px, 0)`;
            });
        };

        const queueAboutPaint = () => {
            if (aboutFrame !== null) {
                return;
            }

            aboutFrame = window.requestAnimationFrame(paintAboutStage);
        };

        aboutStage.addEventListener("pointermove", (event) => {
            aboutPointerX = event.clientX;
            aboutPointerY = event.clientY;
            queueAboutPaint();
        }, { passive: true });

        aboutStage.addEventListener("pointerleave", () => {
            aboutPointerX = window.innerWidth / 2;
            aboutPointerY = window.innerHeight / 2;
            queueAboutPaint();
        });

        window.addEventListener("scroll", queueAboutPaint, { passive: true });
        window.addEventListener("resize", queueAboutPaint, { passive: true });
        queueAboutPaint();
    }

    const tiltTargets = document.querySelectorAll(".sf-panel, .sf-stat-card, .sf-question-card, .sf-overview-card, .sf-project-feature, .sf-project-info-item, .sf-upload-dropzone, .sf-activity-item");
    if (!prefersReducedMotion.matches) {
        tiltTargets.forEach((element) => {
            element.addEventListener("pointermove", (event) => {
                const bounds = element.getBoundingClientRect();
                const offsetX = (event.clientX - bounds.left) / bounds.width - 0.5;
                const offsetY = (event.clientY - bounds.top) / bounds.height - 0.5;

                element.style.transform = `perspective(1000px) rotateX(${offsetY * -2.6}deg) rotateY(${offsetX * 3.4}deg) translateY(-4px)`;
            });

            element.addEventListener("pointerleave", () => {
                element.style.transform = "";
            });
        });
    }

    const toastElements = document.querySelectorAll('[data-studyforge-toast="true"]');
    toastElements.forEach((element) => {
        const toast = new bootstrap.Toast(element, { delay: 3500 });
        toast.show();
    });

    const fileInput = document.getElementById("PdfFile");
    const selectedFileName = document.getElementById("selectedFileName");
    if (fileInput && selectedFileName) {
        const fallbackText = selectedFileName.textContent;
        fileInput.addEventListener("change", () => {
            selectedFileName.textContent = fileInput.files?.length
                ? fileInput.files[0].name
                : fallbackText;
        });
    }

    const overlay = document.getElementById("loadingOverlay");
    const progressBar = document.getElementById("loadingProgressBar");
    const forms = document.querySelectorAll("[data-loading-form='true']");

    forms.forEach((form) => {
        form.addEventListener("submit", () => {
            if (!overlay || !progressBar) {
                return;
            }

            overlay.classList.add("is-visible");
            overlay.setAttribute("aria-hidden", "false");

            let width = 12;
            progressBar.style.width = `${width}%`;

            const interval = window.setInterval(() => {
                width = Math.min(width + 9, 92);
                progressBar.style.width = `${width}%`;
            }, 350);

            window.addEventListener("pageshow", () => window.clearInterval(interval), { once: true });
        });
    });

    const quizForm = document.querySelector("[data-quiz-form='true']");
    const scorePercent = document.querySelector("[data-score-percent='true']");
    const scoreCorrect = document.querySelector("[data-score-correct='true']");
    const scoreAttempted = document.querySelector("[data-score-attempted='true']");
    const scoreNote = document.querySelector("[data-score-note='true']");
    const revealAllButton = document.querySelector("[data-toggle-all-answers='true']");
    const scoreRing = document.querySelector(".sf-score-ring");

    const updateQuizScore = () => {
        if (!quizForm || !scorePercent || !scoreCorrect || !scoreAttempted || !scoreNote) {
            return;
        }

        const cards = quizForm.querySelectorAll("[data-question-card='true']");
        let correct = 0;
        let attempted = 0;

        cards.forEach((card) => {
            const correctAnswer = card.getAttribute("data-correct-answer");
            const checked = card.querySelector("input[type='radio']:checked");
            const state = card.querySelector("[data-answer-state='true']");
            const options = card.querySelectorAll(".sf-choice-option");

            card.classList.remove("is-correct", "is-incorrect");
            options.forEach((option) => {
                const input = option.querySelector("input[type='radio']");
                option.classList.toggle("is-selected", Boolean(input?.checked));
            });

            if (!checked || !correctAnswer) {
                if (state) {
                    state.textContent = "Waiting for selection";
                }
                return;
            }

            attempted += 1;
            if (checked.value === correctAnswer) {
                correct += 1;
                card.classList.add("is-correct");
                if (state) {
                    state.textContent = "Correct";
                }
            } else {
                card.classList.add("is-incorrect");
                if (state) {
                    state.textContent = `Selected ${checked.value}, correct answer: ${correctAnswer}`;
                }
            }
        });

        const percent = attempted === 0 ? 0 : Math.round((correct / attempted) * 100);
        scorePercent.textContent = `${percent}%`;
        scoreCorrect.textContent = correct.toString();
        scoreAttempted.textContent = attempted.toString();
        if (scoreRing) {
            scoreRing.style.setProperty("--sf-score-angle", `${Math.round((percent / 100) * 360)}deg`);
        }
        scoreNote.textContent = attempted === 0
            ? "Start answering to see your score update."
            : `${correct} of ${attempted} answered questions are correct.`;
    };

    if (quizForm) {
        quizForm.addEventListener("change", updateQuizScore);
        updateQuizScore();
    }

    if (revealAllButton) {
        revealAllButton.addEventListener("click", () => {
            document.querySelectorAll("[data-answer-collapse='true']").forEach((panel) => {
                bootstrap.Collapse.getOrCreateInstance(panel, { toggle: false }).show();
            });
        });
    }
})();
