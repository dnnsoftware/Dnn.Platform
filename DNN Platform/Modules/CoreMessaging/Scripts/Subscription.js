// Copyright (c) .NET Foundation. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.

(function ($) {
    window.Subscription = function Subscription (ko, settings, bindingElement) {
        var that = this;
        var scope = document.getElementById(bindingElement);
        function statusElement(name) {
            return $(scope).find('[data-subscription-id="' + name + '"], [id="' + name + '"]');
        }

        function forEachMemberPanel(update) {
            // Resolve live bindings so a partial page update cannot leave stale panels registered.
            $('[data-dnn-subscription-panel]').each(function () {
                var panel = ko.dataFor(this);
                if (panel === that || (panel && that.currentUserId > 0 &&
                    panel.currentUserId === that.currentUserId && panel.portalId === that.portalId)) {
                    update(panel);
                }
            });
        }

        $.extend(this, Subscription.defaultSettings, settings);
        $.extend(this, settings);
	    
		this.requestService = function(path, type, data, success, failure) {
		    $.ajax({
			    type: type,
			    url: that.servicesFramework.getServiceRoot('CoreMessaging') + path,
			    beforeSend: that.servicesFramework.setModuleHeaders,
			    data: data,
			    cache: false
		    }).done(function(response) {
			    success.call(that, response);
		    }).fail(function(xhr, status) {
			    failure.call(that, xhr);
		    });
	    };
	    
        this.servicesFramework = $.ServicesFramework(settings.moduleId);
        this.localizationController = new LocalizationController(settings, that);
        this.subscriptionsViewModel = new SubscriptionsViewModel(ko, settings, that);

        this.localizer = function () {
            return that.localizationController;
        };

        this.getString = function (key) {
            var localizer = that.localizer();
            if (localizer != null) {
                return localizer.getString(key);
            }

            return key;
        };
        
        this.frequencyOptions = [
            { value: '0', text: that.getString('Instant') },
            { value: '1', text: that.getString('Daily') },
            { value: '2', text: that.getString('Hourly') },
            { value: '3', text: that.getString('Weekly') },
            { value: '-1', text: that.getString('Never') }
        ];
        
        this.notifyFrequency = ko.observable(String(this.notifyFrequency));
        this.msgFrequency = ko.observable(String(this.msgFrequency));

        function frequencies() {
            return { NotifyFreq: that.notifyFrequency(), MsgFreq: that.msgFrequency() };
        }

        this.savedFrequencies = frequencies();
        
        this.save = function() {
            var startSearch = function () {
                statusElement('fsFrequency').addClass('searching');
            };

            var finishSearch = function () {
                statusElement('fsFrequency').removeClass('searching');
            };

            var params = frequencies();
            var success = function () {
                forEachMemberPanel(function (panel) {
                    // Refresh only untouched fields in other panels. The sender may already have new edits.
                    if (panel !== that && panel.notifyFrequency() === panel.savedFrequencies.NotifyFreq) {
                        panel.notifyFrequency(params.NotifyFreq);
                    }
                    if (panel !== that && panel.msgFrequency() === panel.savedFrequencies.MsgFreq) {
                        panel.msgFrequency(params.MsgFreq);
                    }
                    panel.savedFrequencies = params;
                });

                statusElement('divUpdated').show();
                statusElement('divUpdated').delay(1800).hide(400);
                finishSearch();
            };

            var failure = function (xhr, status) {
                var localizer = that.localizationController;

                $.dnnAlert({
                    title: localizer.getString('SubscribeFailureTitle'),
                    text: localizer.getString('SubscribeFailure').replace("{0}", status || that.getString('UnknownError'))
                });

                finishSearch();
            };

            startSearch();

            that.requestService('Subscriptions/UpdateSystemSubscription', 'post', params, success, failure);
        };
        
        this['delete'] = function (model) {
            var localizer = that.localizationController;
            
            var success = function () {
                statusElement('divUnsubscribed').show();
                forEachMemberPanel(function (panel) {
                    var list = panel.subscriptionsViewModel;
                    if (list.currentPage() > 0 && list.currentPage() * list.pageSize() >= list.totalCount() - 1) {
                        list.currentPage(list.currentPage() - 1);
                    }
                    list.search();
                });
                statusElement('divUnsubscribed').delay(1800).hide(400);
            };

            var failure = function (xhr, status) {
                $.dnnAlert({
                    title: localizer.getString('SubscribeFailureTitle'),
                    text: localizer.getString('SubscribeFailure').replace("{0}", status || that.getString('UnknownError'))
                });
            };
            
            $("<div class='dnnDialog'></div>").html(localizer.getString('UnsubscribeConfirm'))
                .dialog({
                    modal: true,
                    autoOpen: true,
                    close: function () {
                        $(this).dialog("destroy").remove();
                    },
                    classes: {
                        'ui-dialog': 'dnnFormPopup',
                    },
                    width: 400,
                    height: 200,
                    resizable: false,
                    title: localizer.getString('UnsubscribeConfirmTitle'),
                    buttons:
                        [
                            {
                                id: "ok_button",
                                text: localizer.getString('Yes'),
                                "class": "dnnPrimaryAction",
                                click: function () {

                                    var params = {                
                                        SubscriptionId: model.subscriptionId
                                    };

                                    that.requestService('Subscriptions/DeleteContentSubscription', 'post', params, success, failure);
                                    $(this).dialog("close");
                                }
                            },
                            {
                                id: "no_button",
                                text: localizer.getString('No'),
                                click: function () {
                                    $(this).dialog("close");
                                },
                                "class": "dnnSecondaryAction"
                            }
                        ]
                });
            };
        
        scope.setAttribute('data-dnn-subscription-panel', '');
        ko.applyBindings(this, scope);
    };

    Subscription.defaultSettings = {
        moduleId: -1,
        portalId: 0,
        pageSize: 25,
        notifyFrequency: 2,
        msgFrequency: 0        
    };
})(window.jQuery);
