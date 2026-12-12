define(['baseView', 'loading', 'globalize', 'emby-linkbutton', 'emby-checkbox', 'emby-input', 'emby-button', 'emby-scroller', 'emby-toggle'], function (BaseView, loading, globalize) {
    'use strict';

    var pluginUniqueId = '3e0b7a42-9c15-4f8d-a6b2-71d9c4e85f30';

    var textFields = ['DoubanCookies', 'DoubanImageProxyBaseUrl', 'TmdbApiKey', 'TmdbHost', 'TmdbProxyHost', 'TmdbProxyPort'];
    var toggleFields = ['EnableDoubanAvoidRiskControl', 'EnableDoubanLargePoster', 'EnableDoubanBackdropRaw',
        'EnableTmdb', 'EnableTmdbSearch', 'EnableTmdbMatch', 'EnableTmdbBackdrop', 'EnableTmdbLogo',
        'EnableTmdbOfficialRating', 'EnableTmdbAdult', 'EnableTmdbCollection'];

    var currentPage = null;

    // Emby 的 ServiceStack 序列化结果为 PascalCase，Jellyfin 为 camelCase，这里兼容两种
    function pickField(resp, name) {
        if (!resp) {
            return undefined;
        }

        var lower = name.charAt(0).toLowerCase() + name.slice(1);
        if (resp[name] !== undefined) {
            return resp[name];
        }

        return resp[lower];
    }

    // Emby 的 ApiClient.ajax 返回 fetch 的 Response 对象（Jellyfin 返回已解析的 JSON），统一走 getJSON
    function apiGetJson(url) {
        if (ApiClient.getJSON) {
            return ApiClient.getJSON(url);
        }

        return ApiClient.ajax({ type: 'GET', url: url }).then(function (resp) {
            return resp && resp.json ? resp.json() : resp;
        });
    }

    function each(list, fn) {
        Array.prototype.forEach.call(list || [], fn);
    }

    // ---------- Cookie 展示区 ----------

    function setLoginBadge(page, logged, name) {
        var badge = page.querySelector('#doubanLoginBadge');
        if (!badge) {
            return;
        }

        if (logged) {
            badge.textContent = '已登录' + (name ? '：' + name : '');
            badge.style.color = '#4caf50';
        } else {
            badge.textContent = '未登录';
            badge.style.color = '#999';
        }
    }

    function updateCookieInfo(page) {
        var textarea = page.querySelector('#DoubanCookies');
        var info = page.querySelector('#doubanCookieInfo');
        if (!textarea || !info) {
            return;
        }

        var value = (textarea.value || '').trim();
        if (!value) {
            info.textContent = '未填写 Cookie，刮削将以游客身份进行';
            return;
        }

        var count = value.split(';').filter(function (item) {
            return item.trim();
        }).length;

        info.textContent = '已填写 ' + count + ' 项 Cookie（' + value.length + ' 字符）';
    }

    function setCookieVisible(page, visible) {
        var textarea = page.querySelector('#DoubanCookies');
        var button = page.querySelector('#btnToggleCookie');
        if (!textarea) {
            return;
        }

        textarea.style.webkitTextSecurity = visible ? '' : 'disc';
        if (button) {
            button.textContent = visible ? '隐藏' : '显示';
        }
    }

    // ---------- 登录状态 ----------

    function checkDoubanLogin(page) {
        var msg = page.querySelector('#login_msg');
        if (msg) {
            msg.style.display = 'none';
        }

        apiGetJson(ApiClient.getUrl('Plugins/MetaShark/DoubanCheckLogin')).then(function (resp) {

            var code = pickField(resp, 'Code');
            var name = pickField(resp, 'Msg');

            if (Number(code) === 1) {
                if (msg) {
                    msg.style.color = 'green';
                    msg.textContent = (name ? name + ' ' : '') + '(已生效)';
                    msg.style.display = '';
                }

                setLoginBadge(page, true, name);
            } else {
                if (msg) {
                    msg.style.color = 'red';
                    msg.textContent = '(已失效)';
                    msg.style.display = '';
                }

                setLoginBadge(page, false, '');
            }
        }, function () {
            if (msg) {
                msg.style.color = 'red';
                msg.textContent = '(检查失败)';
                msg.style.display = '';
            }
        });
    }

    // ---------- 扫码登录 ----------

    function startDoubanQrLogin() {

        var btn = document.querySelector('#btnDoubanQrLogin');
        var msg = document.querySelector('#doubanQrMsg');
        var area = document.querySelector('#doubanQrArea');
        var img = document.querySelector('#doubanQrImage');

        if (!btn || !msg || !area || !img) {
            return;
        }

        btn.disabled = true;
        area.style.display = '';
        msg.textContent = '正在获取二维码...';

        apiGetJson(ApiClient.getUrl('Plugins/MetaShark/DoubanQrLogin')).then(function (resp) {

            var state = pickField(resp, 'State');
            var sessionId = pickField(resp, 'SessionId');

            if (!resp || state === 'expired' || !sessionId) {
                msg.textContent = pickField(resp, 'Message') || '获取二维码失败，请稍后重试';
                btn.disabled = false;
                return;
            }

            img.src = ApiClient.getUrl('Plugins/MetaShark/DoubanQrImage?SessionId=' + encodeURIComponent(sessionId));
            msg.textContent = pickField(resp, 'Message') || '请使用豆瓣 App 扫描二维码';
            pollDoubanQrLogin(sessionId, btn);
        }, function () {
            msg.textContent = '获取二维码失败，请稍后重试';
            btn.disabled = false;
        });
    }

    function pollDoubanQrLogin(sessionId, btn) {

        var msg = document.querySelector('#doubanQrMsg');

        apiGetJson(ApiClient.getUrl('Plugins/MetaShark/DoubanQrLoginStatus?SessionId=' + encodeURIComponent(sessionId))).then(function (resp) {

            if (!resp) {
                return;
            }

            var state = pickField(resp, 'State');

            if (state === 'success') {
                var name = pickField(resp, 'Name');
                msg.textContent = '登录成功' + (name ? '：' + name : '');
                btn.disabled = false;
                document.querySelector('#doubanQrArea').style.display = 'none';

                // 重新拉取配置，把新写入的 Cookie 显示出来
                ApiClient.getPluginConfiguration(pluginUniqueId).then(function (config) {
                    loadPage(currentPage, config);
                });

                return;
            }

            if (state === 'expired') {
                msg.textContent = pickField(resp, 'Message') || '登录会话已失效';
                btn.disabled = false;
                return;
            }

            msg.textContent = pickField(resp, 'Message') || '等待扫码';
            setTimeout(function () {
                pollDoubanQrLogin(sessionId, btn);
            }, 2500);
        }, function () {
            btn.disabled = false;
        });
    }

    // ---------- 配置导出 / 导入 ----------

    function showTransferMsg(text, ok) {
        var msg = document.querySelector('#transferMsg');
        if (!msg) {
            return;
        }

        msg.textContent = text;
        msg.style.color = ok ? '#4caf50' : '#e6a23c';
        msg.style.display = '';
    }

    function exportConfig() {
        ApiClient.getPluginConfiguration(pluginUniqueId).then(function (config) {
            var payload = {
                plugin: 'Emby.Plugin.MetaShark',
                version: config.Version || '',
                exportedAt: new Date().toISOString(),
                config: {
                    DoubanCookies: config.DoubanCookies || '',
                    EnableDoubanAvoidRiskControl: !!config.EnableDoubanAvoidRiskControl,
                    EnableDoubanLargePoster: !!config.EnableDoubanLargePoster,
                    EnableDoubanBackdropRaw: !!config.EnableDoubanBackdropRaw,
                    DoubanImageProxyBaseUrl: config.DoubanImageProxyBaseUrl || '',
                    EnableTmdb: !!config.EnableTmdb,
                    EnableTmdbSearch: !!config.EnableTmdbSearch,
                    EnableTmdbMatch: !!config.EnableTmdbMatch,
                    EnableTmdbBackdrop: !!config.EnableTmdbBackdrop,
                    EnableTmdbLogo: !!config.EnableTmdbLogo,
                    EnableTmdbOfficialRating: !!config.EnableTmdbOfficialRating,
                    EnableTmdbAdult: !!config.EnableTmdbAdult,
                    EnableTmdbCollection: !!config.EnableTmdbCollection,
                    TmdbApiKey: config.TmdbApiKey || '',
                    TmdbHost: config.TmdbHost || '',
                    TmdbProxyType: config.TmdbProxyType || '',
                    TmdbProxyHost: config.TmdbProxyHost || '',
                    TmdbProxyPort: config.TmdbProxyPort || ''
                }
            };

            var blob = new Blob([JSON.stringify(payload, null, 2)], { type: 'application/json' });
            var url = URL.createObjectURL(blob);
            var link = document.createElement('a');
            var stamp = new Date().toISOString().slice(0, 10);
            link.href = url;
            link.download = 'metashark-emby-config-' + stamp + '.json';
            document.body.appendChild(link);
            link.click();
            setTimeout(function () {
                URL.revokeObjectURL(url);
                document.body.removeChild(link);
            }, 0);

            showTransferMsg('配置已导出', true);
        });
    }

    function importConfig(file) {
        if (!file) {
            return;
        }

        var reader = new FileReader();
        reader.onload = function (e) {
            var payload;
            try {
                payload = JSON.parse(e.target.result);
            } catch (err) {
                showTransferMsg('导入失败：文件不是合法的 JSON', false);
                return;
            }

            var incoming = payload.config || payload;
            if (!incoming || typeof incoming !== 'object') {
                showTransferMsg('导入失败：文件内容格式不正确', false);
                return;
            }

            ApiClient.ajax({
                type: 'POST',
                url: ApiClient.getUrl('Plugins/MetaShark/ConfigImport'),
                data: incoming,
                dataType: 'json'
            }).then(function (resp) {

                var success = pickField(resp, 'Success');
                var message = pickField(resp, 'Message');

                showTransferMsg(message || (success ? '配置已导入' : '导入失败'), !!success);

                ApiClient.getPluginConfiguration(pluginUniqueId).then(function (config) {
                    loadPage(currentPage, config);
                });
            }, function () {
                showTransferMsg('导入失败：服务端未接受该配置', false);
            });
        };
        reader.readAsText(file);
    }

    // ---------- 选项卡 ----------

    function initTabs(page) {
        var buttons = page.querySelectorAll('.emby-tab-button');
        var panels = page.querySelectorAll('.tabContent');

        each(buttons, function (button) {
            button.addEventListener('click', function () {
                var index = button.getAttribute('data-index');

                each(buttons, function (item) {
                    item.classList.remove('emby-tab-button-active');
                });

                button.classList.add('emby-tab-button-active');

                each(panels, function (panel) {
                    if (panel.getAttribute('data-tab-index') === index) {
                        panel.classList.add('is-active');
                    } else {
                        panel.classList.remove('is-active');
                    }
                });
            });
        });

        // 默认选中第一个
        if (buttons.length) {
            buttons[0].classList.add('emby-tab-button-active');
        }
    }

    // ---------- 页面加载 ----------

    function changeProxyDisplay(page) {
        var proxyType = page.querySelector('#TmdbProxyType');
        var host = page.querySelector('#proxyHostContainer');
        var port = page.querySelector('#proxyPortContainer');
        var enabled = proxyType && proxyType.value;

        if (host) {
            host.style.display = enabled ? '' : 'none';
        }

        if (port) {
            port.style.display = enabled ? '' : 'none';
        }
    }

    function loadPage(page, config) {
        if (!page) {
            return;
        }

        var version = page.querySelector('#current_version');
        if (version) {
            version.textContent = 'v' + (config.Version || '');
        }

        each(textFields, function (id) {
            var el = page.querySelector('#' + id);
            if (el) {
                el.value = config[id] === undefined || config[id] === null ? '' : config[id];
            }
        });

        each(toggleFields, function (id) {
            var el = page.querySelector('#' + id);
            if (el) {
                el.checked = !!config[id];
            }
        });

        var proxyType = page.querySelector('#TmdbProxyType');
        if (proxyType) {
            proxyType.value = config.TmdbProxyType || '';
        }

        changeProxyDisplay(page);
        updateCookieInfo(page);
        checkDoubanLogin(page);

        loading.hide();
    }

    function View(view, params) {
        BaseView.apply(this, arguments);

        var page = view;
        currentPage = page;

        initTabs(page);

        var form = page.querySelector('form');
        if (form) {
            form.addEventListener('submit', onSubmit);
        }

        var proxyType = page.querySelector('#TmdbProxyType');
        if (proxyType) {
            proxyType.addEventListener('change', function () {
                changeProxyDisplay(page);
            });
        }

        var checkBtn = page.querySelector('#btnCheckDoubanLogin');
        if (checkBtn) {
            checkBtn.addEventListener('click', function () {
                checkDoubanLogin(page);
            });
        }

        var qrBtn = page.querySelector('#btnDoubanQrLogin');
        if (qrBtn) {
            qrBtn.addEventListener('click', function () {
                startDoubanQrLogin();
            });
        }

        var toggleBtn = page.querySelector('#btnToggleCookie');
        if (toggleBtn) {
            toggleBtn.addEventListener('click', function () {
                setCookieVisible(page, toggleBtn.textContent === '显示');
            });
        }

        var clearBtn = page.querySelector('#btnClearCookie');
        if (clearBtn) {
            clearBtn.addEventListener('click', function () {
                var textarea = page.querySelector('#DoubanCookies');
                if (textarea) {
                    textarea.value = '';
                }

                updateCookieInfo(page);
                setLoginBadge(page, false, '');
            });
        }

        var exportBtn = page.querySelector('#btnExportConfig');
        if (exportBtn) {
            exportBtn.addEventListener('click', function () {
                exportConfig();
            });
        }

        var importBtn = page.querySelector('#btnImportConfig');
        var fileInput = page.querySelector('#fileImportConfig');
        if (importBtn && fileInput) {
            importBtn.addEventListener('click', function () {
                fileInput.click();
            });

            fileInput.addEventListener('change', function () {
                if (fileInput.files && fileInput.files.length) {
                    importConfig(fileInput.files[0]);
                    fileInput.value = '';
                }
            });
        }

        var textarea = page.querySelector('#DoubanCookies');
        if (textarea) {
            textarea.addEventListener('input', function () {
                updateCookieInfo(page);
            });

            // 默认以掩码显示
            setCookieVisible(page, false);
        }
    }

    Object.assign(View.prototype, BaseView.prototype);

    View.prototype.onResume = function (options) {

        BaseView.prototype.onResume.apply(this, arguments);

        loading.show();

        var page = this.view;
        currentPage = page;

        ApiClient.getPluginConfiguration(pluginUniqueId).then(function (config) {
            loadPage(page, config);
        }, function () {
            loading.hide();
        });
    };

    function onSubmit(e) {

        loading.show();

        var page = this.closest('.view') || document;

        ApiClient.getPluginConfiguration(pluginUniqueId).then(function (config) {

            each(textFields, function (id) {
                var el = page.querySelector('#' + id);
                if (el) {
                    config[id] = el.value;
                }
            });

            each(toggleFields, function (id) {
                var el = page.querySelector('#' + id);
                if (el) {
                    config[id] = el.checked;
                }
            });

            var proxyType = page.querySelector('#TmdbProxyType');
            if (proxyType) {
                config.TmdbProxyType = proxyType.value;
            }

            ApiClient.updatePluginConfiguration(pluginUniqueId, config).then(function (result) {
                Dashboard.processServerConfigurationUpdateResult(result);
                loadPage(page, config);
            });
        });

        e.preventDefault();
        e.stopPropagation();
        return false;
    }

    return View;
});
